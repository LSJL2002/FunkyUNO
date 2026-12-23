using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Connection to Photon: the lobby (room list), creating/joining/leaving rooms, and sending messages.
/// Uses Shared mode, because Host mode isn't supported in web builds.
/// Who is in the room, chat, kicking etc. is handled by RoomSession on the same object.
/// </summary>
[RequireComponent(typeof(RoomSession))]
public class NetworkManager : MonoBehaviour, INetworkRunnerCallbacks
{
    public static NetworkManager Instance { get; private set; }
    const string PropLocked = "lk";
    const string PropHostName = "hn";
    const string PropRoomName = "rn";
    const string PropMaxPlayers = "mp";
    const string PropRounds = "rd";

    [Header("Rooms")]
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
    public RoomSession Room { get; private set; }
    public int LocalPlayerId => Runner != null ? Runner.LocalPlayer.PlayerId : -1;
    public bool InRoom => State == NetworkState.InRoom;
    public IReadOnlyList<LobbyRoom> Rooms => _rooms;

    /// <summary>Room list changed (fires while in the lobby).</summary>
    public event Action<IReadOnlyList<LobbyRoom>> RoomListUpdated;
    /// <summary>State changed: Offline / ConnectingToLobby / InLobby / JoiningRoom / InRoom.</summary>
    public event Action<NetworkState> StateChanged;
    /// <summary>A player disconnected from the room (player id).</summary>
    public event Action<int> PlayerLeft;
    /// <summary>
    /// Data from another player in the room. It has no sender: in Shared mode Fusion reports the receiver
    /// instead, so RoomSession writes the sender's id inside the message.
    /// </summary>
    public event Action<byte[]> MessageReceived;
    /// <summary>You left or were removed from a room. The string is a message you can show.</summary>
    public event Action<string> RoomLeft;
    /// <summary>Something failed (create/join/lobby). The string is a message you can show.</summary>
    public event Action<string> Error;

    readonly List<LobbyRoom> _rooms = new List<LobbyRoom>();
    bool _leavingOnPurpose;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Room = GetComponent<RoomSession>();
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
        var result = await Runner.JoinSessionLobby(SessionLobby.Shared);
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

    /// <summary>Create a room. Use RoomSession.Create, which also sets up the player list.</summary>
    public async Task<bool> CreateRoom(CreateRoomRequest request)
    {
        if (!CanStart()) return false;
        return await StartSession(new StartGameArgs
        {
            GameMode = GameMode.Shared,
            // A unique id, so two rooms can have the same visible name without players landing in the wrong one.
            SessionName = Guid.NewGuid().ToString("N"),
            // Photon can't resize a room later, so make it as big as allowed; RoomSession enforces the owner's limit.
            PlayerCount = CreateRoomFormModel.MaxPlayers,
            SessionProperties = new Dictionary<string, SessionProperty>
            {
                [PropRoomName] = request.RoomName,
                [PropHostName] = PlayerName,
                [PropLocked] = request.IsPrivate,
                [PropMaxPlayers] = request.MaxPlayers,
                [PropRounds] = request.MaxRounds,
            },
            EnableClientSessionCreation = true,
            IsVisible = true,
            IsOpen = true,
        });
    }

    /// <summary>Connect to an existing room. Use RoomSession.Join, which also asks the owner to let you in.</summary>
    public async Task<bool> JoinRoom(string roomId)
    {
        if (string.IsNullOrEmpty(roomId)) { Fail("Pick a room to join."); return false; }
        if (!CanStart()) return false;
        return await StartSession(new StartGameArgs
        {
            GameMode = GameMode.Shared,
            SessionName = roomId,
            EnableClientSessionCreation = false, // fail if the room is gone, don't make a new empty one
        });
    }

    /// <summary>Owner: update what the room list shows, and stop new players joining while it's full.</summary>
    public void UpdateRoomInfo(int maxPlayers, int rounds, bool isOpen)
    {
        if (!InRoom || Runner == null || !Runner.SessionInfo.IsValid) return;
        Runner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty>
        {
            [PropMaxPlayers] = maxPlayers,
            [PropRounds] = rounds,
        });
        if (Runner.SessionInfo.IsOpen != isOpen) Runner.SessionInfo.IsOpen = isOpen;
    }

    /// <summary>Send data to one player in the room.</summary>
    public void SendTo(int playerId, byte[] data)
    {
        if (!InRoom || Runner == null) return;
        foreach (PlayerRef player in Runner.ActivePlayers)
            if (player.PlayerId == playerId && player != Runner.LocalPlayer)
                Runner.SendReliableDataToPlayer(player, default, data);
    }

    /// <summary>Send data to everyone else in the room.</summary>
    public void SendToOthers(byte[] data)
    {
        if (!InRoom || Runner == null) return;
        foreach (PlayerRef player in Runner.ActivePlayers)
            if (player != Runner.LocalPlayer)
                Runner.SendReliableDataToPlayer(player, default, data);
    }

    ///Leave the current room and go back to the lobby room list.
    public async Task LeaveRoom()
    {
        if (Runner == null) return;
        _leavingOnPurpose = true;
        await Runner.Shutdown();
        // OnShutdown cleans up and rejoins the lobby.
    }

    /// <summary>Owner only: load the game scene for everyone in the room.</summary>
    public void StartMatch(string gameSceneName)
    {
        if (Runner == null || !Runner.IsSharedModeMasterClient) { Debug.LogWarning("[Network] Only the owner can start the match."); return; }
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
        // Still connecting to the lobby? Wait for that first, the runner can only do one thing at a time.
        while (State == NetworkState.ConnectingToLobby) await Awaitable.NextFrameAsync();

        // Re-use the lobby runner so the room list connection hands over smoothly.
        if (Runner == null) CreateRunner();
        args.SceneManager = Runner.GetComponent<NetworkSceneManagerDefault>();
        SetState(NetworkState.JoiningRoom);

        var result = await Runner.StartGame(args);
        if (!result.Ok)
        {
            Fail(Describe(result.ShutdownReason));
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

    static string Describe(ShutdownReason reason)
    {
        switch (reason)
        {
            case ShutdownReason.Ok: return "You left the room.";
            case ShutdownReason.GameNotFound: return "That room doesn't exist anymore.";
            case ShutdownReason.GameIsFull: return "That room is full.";
            case ShutdownReason.GameClosed: return "That room is closed.";
            case ShutdownReason.GameIdAlreadyExists: return "A room with that name already exists.";
            case ShutdownReason.ConnectionRefused: return "Connection refused.";
            case ShutdownReason.DisconnectedByPluginLogic: return "Disconnected from the room.";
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
        string Text(string key) => s.Properties != null && s.Properties.TryGetValue(key, out var v) && v.IsString ? (string)v : "";
        int Number(string key, int fallback) => s.Properties != null && s.Properties.TryGetValue(key, out var v) && v.IsInt ? (int)v : fallback;
        bool locked = s.Properties != null && s.Properties.TryGetValue(PropLocked, out var lk) && lk.IsBool && (bool)lk;
        return new LobbyRoom(s.Name, Text(PropRoomName), Text(PropHostName), s.PlayerCount,
            Number(PropMaxPlayers, s.MaxPlayers), Number(PropRounds, 0), s.IsOpen, locked);
    }

    // ------------------------------------------------------------------ Fusion callbacks
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
    {
        _rooms.Clear();
        foreach (var s in sessionList)
            if (s.IsValid && s.IsVisible) _rooms.Add(ToLobbyRoom(s));
        RoomListUpdated?.Invoke(_rooms);
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (runner == Runner) PlayerLeft?.Invoke(player.PlayerId);
    }

    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
    {
        if (runner == Runner) MessageReceived?.Invoke(data.ToArray());
    }

    public async void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        if (runner != Runner) return;
        bool wasInRoom = State == NetworkState.InRoom;
        bool onPurpose = _leavingOnPurpose;
        _leavingOnPurpose = false;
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
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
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
    public readonly string Id;   // Photon's session name (unique); Name is what players see
    public readonly string Name;
    public readonly string HostName;
    public readonly int PlayerCount;
    public readonly int MaxPlayers;
    public readonly int Rounds;
    public readonly bool IsOpen;
    public readonly bool IsLocked;

    public bool IsFull => PlayerCount >= MaxPlayers;
    public bool CanJoin => IsOpen && !IsFull;

    public LobbyRoom(string id, string name, string hostName, int playerCount, int maxPlayers, int rounds, bool isOpen, bool isLocked)
    {
        Id = id;
        Name = name;
        HostName = hostName;
        PlayerCount = playerCount;
        MaxPlayers = maxPlayers;
        Rounds = rounds;
        IsOpen = isOpen;
        IsLocked = isLocked;
    }
}
