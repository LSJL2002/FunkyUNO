using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetworkManager : MonoBehaviour, INetworkRunnerCallbacks
{
    public static NetworkManager Instance { get; private set; }
    const string PropLocked = "lk";
    const string PropHostName = "hn";
    const int MaxPasswordBytes = 100;

    [Header("Rooms")]
    [SerializeField, Range(2, 10)] int defaultMaxPlayers = 4;
    [Tooltip("Join the lobby automatically on start so the room list fills in.")]
    [SerializeField] bool joinLobbyOnStart = true;

    public const int MaxPlayerNameLength = PlayerProfile.MaxNameLength;
    public string PlayerName
    {
        get => PlayerProfile.Name;
        set => PlayerProfile.Name = value;
    }

    public NetworkRunner Runner { get; private set; }
    public NetworkState State { get; private set; } = NetworkState.Offline;
    public bool IsHost => Runner != null && Runner.IsServer;
    public bool InRoom => State == NetworkState.InRoom;
    public IReadOnlyList<LobbyRoom> Rooms => _rooms;

    /// <summary>Room list changed (fires while in the lobby).</summary>
    public event Action<IReadOnlyList<LobbyRoom>> RoomListUpdated;
    /// <summary>State changed: Offline / ConnectingToLobby / InLobby / JoiningRoom / InRoom.</summary>
    public event Action<NetworkState> StateChanged;
    /// <summary>A player (including you) entered the room.</summary>
    public event Action<PlayerRef> PlayerJoined;
    /// <summary>A player left the room.</summary>
    public event Action<PlayerRef> PlayerLeft;
    /// <summary>You left or were removed from a room. The string is a message you can show.</summary>
    public event Action<string> RoomLeft;
    /// <summary>Something failed (create/join/lobby). The string is a message you can show.</summary>
    public event Action<string> Error;

    readonly List<LobbyRoom> _rooms = new List<LobbyRoom>();
    string _roomPassword;      // only set on the host
    bool _leavingOnPurpose;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    async void Start()
    {
        if (joinLobbyOnStart) await JoinLobby();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public async Task<bool> JoinLobby()
    {
        if (State == NetworkState.InLobby || State == NetworkState.ConnectingToLobby) return true;
        if (InRoom) return false;

        CreateRunner();
        SetState(NetworkState.ConnectingToLobby);
        var result = await Runner.JoinSessionLobby(SessionLobby.ClientServer);
        if (!result.Ok)
        {
            Fail("Couldn't connect to the lobby: " + Describe(result.ShutdownReason));
            await DestroyRunner();
            SetState(NetworkState.Offline);
            return false;
        }
        SetState(NetworkState.InLobby);
        return true;
    }

    /// <summary>Create a room and become its host. Leave password empty for an open room.</summary>
    public async Task<bool> CreateRoom(string roomName, int maxPlayers = 0, string password = null)
    {
        roomName = roomName?.Trim();
        if (string.IsNullOrEmpty(roomName)) { Fail("Enter a room name."); return false; }
        if (!CanStart()) return false;
        if (password != null && Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
        {
            Fail("That password is too long.");
            return false;
        }

        _roomPassword = string.IsNullOrEmpty(password) ? null : password;
        var props = new Dictionary<string, SessionProperty>
        {
            [PropLocked] = _roomPassword != null,
            [PropHostName] = PlayerName,
        };

        return await StartSession(new StartGameArgs
        {
            GameMode = GameMode.Host,
            SessionName = roomName,
            PlayerCount = maxPlayers > 0 ? maxPlayers : defaultMaxPlayers,
            SessionProperties = props,
            IsVisible = true,
            IsOpen = true,
        });
    }

    /// Join a room by name (e.g. from the room list). Pass the password for locked rooms.
    public async Task<bool> JoinRoom(string roomName, string password = null)
    {
        if (string.IsNullOrEmpty(roomName)) { Fail("Pick a room to join."); return false; }
        if (!CanStart()) return false;

        _roomPassword = null;
        return await StartSession(new StartGameArgs
        {
            GameMode = GameMode.Client,
            SessionName = roomName,
            ConnectionToken = string.IsNullOrEmpty(password) ? null : Encoding.UTF8.GetBytes(password),
        });
    }

    ///Leave the current room and go back to the lobby room list.
    public async Task LeaveRoom()
    {
        if (Runner == null) return;
        _leavingOnPurpose = true;
        await Runner.Shutdown();
        // OnShutdown cleans up and rejoins the lobby.
    }

    ///Host only: load the game scene for everyone in the room.
    public void StartMatch(string gameSceneName)
    {
        if (!IsHost) { Debug.LogWarning("[Network] Only the host can start the match."); return; }
        int index = SceneUtility.GetBuildIndexByScenePath(gameSceneName);
        if (index < 0)
        {
            Fail($"Scene '{gameSceneName}' isn't in the build's scene list.");
            return;
        }
        Runner.LoadScene(SceneRef.FromIndex(index), LoadSceneMode.Single, LocalPhysicsMode.None, true);
    }

    bool CanStart()
    {
        if (State == NetworkState.JoiningRoom) { Fail("Already joining a room..."); return false; }
        if (InRoom) { Fail("Leave your current room first."); return false; }
        return true;
    }

    async Task<bool> StartSession(StartGameArgs args)
    {
        // Re-use the lobby runner so the room list connection hands over smoothly.
        if (Runner == null) CreateRunner();
        args.SceneManager = Runner.GetComponent<NetworkSceneManagerDefault>();
        SetState(NetworkState.JoiningRoom);

        var result = await Runner.StartGame(args);
        if (!result.Ok)
        {
            Fail(Describe(result.ShutdownReason, args.GameMode == GameMode.Client));
            // A failed start leaves the runner unusable: throw it away and go back to the room list.
            await DestroyRunner();
            SetState(NetworkState.Offline);
            await JoinLobby();
            return false;
        }

        SetState(NetworkState.InRoom);
        return true;
    }

    void CreateRunner()
    {
        if (Runner != null) return;
        // The runner lives on its own child object: Fusion destroys that object on shutdown,
        // and this manager has to survive that.
        var go = new GameObject("NetworkRunner");
        go.transform.SetParent(transform, false);
        Runner = go.AddComponent<NetworkRunner>();
        go.AddComponent<NetworkSceneManagerDefault>();
        Runner.ProvideInput = true;
        Runner.AddCallbacks(this);
    }

    async Task DestroyRunner()
    {
        if (Runner == null) return;
        var r = Runner;
        Runner = null;
        if (!r) return;
        r.RemoveCallbacks(this);
        if (r.IsRunning) await r.Shutdown();
        if (r) Destroy(r.gameObject);
    }

    void SetState(NetworkState s)
    {
        if (State == s) return;
        State = s;
        StateChanged?.Invoke(s);
    }

    void Fail(string message)
    {
        Debug.LogWarning("[Network] " + message);
        Error?.Invoke(message);
    }

    static string Describe(ShutdownReason reason, bool joining = false)
    {
        switch (reason)
        {
            case ShutdownReason.Ok: return "You left the room.";
            case ShutdownReason.GameNotFound: return "That room doesn't exist anymore.";
            case ShutdownReason.GameIsFull: return "That room is full.";
            case ShutdownReason.GameClosed: return "That room is closed.";
            case ShutdownReason.GameIdAlreadyExists: return "A room with that name already exists.";
            case ShutdownReason.ConnectionRefused: return joining ? "Wrong password." : "Connection refused.";
            case ShutdownReason.DisconnectedByPluginLogic: return "The host closed the room.";
            case ShutdownReason.ConnectionTimeout:
            case ShutdownReason.OperationTimeout:
            case ShutdownReason.PhotonCloudTimeout: return "Connection timed out.";
            case ShutdownReason.MaxCcuReached: return "The server is full right now. Try again later.";
            case ShutdownReason.InvalidAuthentication: return "Photon App ID is missing or invalid (check Fusion Hub).";
            default: return "Network error: " + reason;
        }
    }

    static LobbyRoom ToLobbyRoom(SessionInfo s)
    {
        bool locked = s.Properties != null && s.Properties.TryGetValue(PropLocked, out var lk) && lk.IsBool && (bool)lk;
        string host = s.Properties != null && s.Properties.TryGetValue(PropHostName, out var hn) && hn.IsString ? (string)hn : "";
        return new LobbyRoom(s.Name, host, s.PlayerCount, s.MaxPlayers, s.IsOpen, locked);
    }

    // ------------------------------------------------------------------ Fusion callbacks
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
    {
        _rooms.Clear();
        foreach (var s in sessionList)
            if (s.IsValid && s.IsVisible) _rooms.Add(ToLobbyRoom(s));
        RoomListUpdated?.Invoke(_rooms);
    }

    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
    {
        if (_roomPassword == null) { request.Accept(); return; }
        string given = token != null ? Encoding.UTF8.GetString(token) : "";
        if (given == _roomPassword) request.Accept();
        else request.Refuse();
    }

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) => PlayerJoined?.Invoke(player);
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) => PlayerLeft?.Invoke(player);

    public async void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        if (runner != Runner) return;
        bool wasInRoom = State == NetworkState.InRoom;
        bool onPurpose = _leavingOnPurpose;
        _leavingOnPurpose = false;
        _roomPassword = null;
        Runner = null;
        _rooms.Clear();
        SetState(NetworkState.Offline);

        if (wasInRoom) RoomLeft?.Invoke(onPurpose ? "You left the room." : Describe(shutdownReason));
        if (runner) Destroy(runner.gameObject);

        if (wasInRoom && this != null) await JoinLobby();
    }

    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        Debug.Log("[Network] Disconnected from host: " + reason);
    }

    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
    {
        Debug.Log("[Network] Connect failed: " + reason);
    }

    // Not used yet; required by INetworkRunnerCallbacks.
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
}

public enum NetworkState
{
    Offline,
    ConnectingToLobby,
    InLobby,
    JoiningRoom,
    InRoom,
}

///What the lobby UI needs to draw one room row.
public readonly struct LobbyRoom
{
    public readonly string Name;
    public readonly string HostName;
    public readonly int PlayerCount;
    public readonly int MaxPlayers;
    public readonly bool IsOpen;
    public readonly bool IsLocked;

    public bool IsFull => PlayerCount >= MaxPlayers;
    public bool CanJoin => IsOpen && !IsFull;

    public LobbyRoom(string name, string hostName, int playerCount, int maxPlayers, bool isOpen, bool isLocked)
    {
        Name = name;
        HostName = hostName;
        PlayerCount = playerCount;
        MaxPlayers = maxPlayers;
        IsOpen = isOpen;
        IsLocked = isLocked;
    }
}
