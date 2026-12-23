using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The online room you are in: who is here, the settings, chat and kicking.
///
/// The owner's game is in charge. Joining works like this:
///   1. the joiner connects and sends Hello (name + password) until someone answers
///   2. the owner checks the password and the player limit, then answers State (let in) or Reject
///   3. after every change the owner sends State (player list + settings) to everyone
/// Chat goes straight to everyone. Messages from people who aren't on the owner's list are ignored.
/// If the owner leaves, the room closes.
/// </summary>
public class RoomSession : MonoBehaviour
{
    private const float JoinTimeout = 10f;
    private const int NoOne = -1;

    private enum MessageType { Hello, State, Reject, Chat }

    [Serializable]
    private class Message
    {
        public MessageType type;
        public int from;         // sender's player id
        public string text;      // Hello: password, Reject: reason, Chat: the message
        public string name;      // Hello: player name
        public RoomState state;  // State only
    }

    [Serializable]
    private class RoomState
    {
        public string roomName;
        public int maxPlayers;
        public int rounds;
        public bool isPrivate;
        public int kickedId = NoOne;
        public List<Member> members = new();
    }

    [Serializable]
    private class Member
    {
        public int id;
        public string name;
    }

    // These fire for things OTHER players did; your own clicks are already on your screen.
    public event Action<RoomPlayer> PlayerJoined;
    public event Action<int, bool> PlayerLeft;              // id, was kicked
    public event Action<CreateRoomRequest> SettingsChanged;
    public event Action<int, string> ChatReceived;          // sender id, text
    /// <summary>The room ended for you (kicked, owner left, connection lost), with a message to show.</summary>
    public event Action<string> Closed;

    public bool IsActive { get; private set; }
    public bool IsOwner => IsActive && ownerId == LocalId;
    public int LocalId => network.LocalPlayerId;
    public CreateRoomRequest Settings { get; private set; }
    public IReadOnlyList<RoomPlayer> Players => players;

    private readonly List<RoomPlayer> players = new();
    private NetworkManager network;
    private int ownerId = NoOne;
    private bool waitingForOwner;
    private string joinError;

    private void Awake()
    {
        network = GetComponent<NetworkManager>();
        network.MessageReceived += OnMessage;
        network.PlayerLeft += OnPlayerDisconnected;
        network.RoomLeft += OnConnectionEnded;
    }

    private void OnDestroy()
    {
        network.MessageReceived -= OnMessage;
        network.PlayerLeft -= OnPlayerDisconnected;
        network.RoomLeft -= OnConnectionEnded;
    }

    // ---------------------------------------------------------------- create / join / leave
    /// <summary>Returns null when it worked, otherwise a message to show.</summary>
    public async Task<string> Create(CreateRoomRequest request)
    {
        string error = await Connect(() => network.CreateRoom(request));
        if (error != null) return error;

        Settings = request;
        ownerId = LocalId;
        players.Clear();
        players.Add(new RoomPlayer(LocalId, PlayerProfile.Name, true));
        IsActive = true;
        return null;
    }

    /// <summary>Returns null when the owner let you in, otherwise a message to show.</summary>
    public async Task<string> Join(string roomId, string password)
    {
        string error = await Connect(() => network.JoinRoom(roomId));
        if (error != null) return error;

        waitingForOwner = true;
        joinError = null;
        ownerId = NoOne;
        byte[] hello = Pack(new Message { type = MessageType.Hello, name = PlayerProfile.Name, text = password ?? "" });
        float start = Time.realtimeSinceStartup, nextHello = 0f;
        while (waitingForOwner)
        {
            float now = Time.realtimeSinceStartup;
            if (now - start > JoinTimeout) { joinError = "The room didn't answer. Try again."; break; }
            if (now >= nextHello) { network.SendToOthers(hello); nextHello = now + 1f; }
            await Awaitable.NextFrameAsync();
        }
        waitingForOwner = false;

        if (joinError != null) await network.LeaveRoom();
        return joinError;
    }

    public async Task Leave()
    {
        IsActive = false;
        waitingForOwner = false;
        players.Clear();
        await network.LeaveRoom();
    }

    private async Task<string> Connect(Func<Task<bool>> connect)
    {
        string error = "Couldn't connect. Try again.";
        void Remember(string message) => error = message;
        network.Error += Remember;
        try { return await connect() ? null : error; }
        finally { network.Error -= Remember; }
    }

    // ---------------------------------------------------------------- your actions
    public void SendChat(string text)
    {
        if (IsActive) network.SendToOthers(Pack(new Message { type = MessageType.Chat, text = text }));
    }

    public void ChangeSettings(int maxPlayers, int rounds)
    {
        if (!IsOwner) return;
        Settings = new CreateRoomRequest(Settings.RoomName, maxPlayers, rounds, Settings.IsPrivate, Settings.Password);
        SendState();
    }

    /// <summary>
    /// Owner only. Shared mode has no server that can cut a player's connection, so their game is told to leave.
    /// Either way they are off the list, so everyone ignores them from now on.
    /// </summary>
    public void Kick(int playerId)
    {
        if (!IsOwner || playerId == LocalId || players.RemoveAll(p => p.Id == playerId) == 0) return;
        Reject(playerId, "You were kicked from the room.");
        SendState(kickedId: playerId);
    }

    // ---------------------------------------------------------------- from the network
    private void OnMessage(byte[] data)
    {
        Message message;
        try { message = JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(data)); }
        catch (ArgumentException) { return; } // not ours / damaged
        if (message == null) return;
        int senderId = message.from;

        switch (message.type)
        {
            case MessageType.Hello:
                if (IsOwner) OnHello(senderId, message);
                break;
            case MessageType.State:
                if (waitingForOwner || (IsActive && !IsOwner && senderId == ownerId)) OnState(senderId, message.state);
                break;
            case MessageType.Reject:
                if (waitingForOwner) { joinError = message.text; waitingForOwner = false; }
                else if (IsActive && !IsOwner && senderId == ownerId) Close(message.text);
                break;
            case MessageType.Chat:
                if (IsActive && Find(senderId) != null) ChatReceived?.Invoke(senderId, message.text);
                break;
        }
    }

    private void OnHello(int senderId, Message hello)
    {
        if (Find(senderId) == null)
        {
            if (Settings.IsPrivate && hello.text != Settings.Password) { Reject(senderId, "Wrong password."); return; }
            if (players.Count >= Settings.MaxPlayers) { Reject(senderId, "That room is full."); return; }

            string playerName = PlayerProfile.Clean(hello.name);
            var player = new RoomPlayer(senderId, playerName.Length > 0 ? playerName : "Player", false);
            players.Add(player);
            PlayerJoined?.Invoke(player);
        }
        SendState();
    }

    private void OnState(int senderId, RoomState state)
    {
        if (state?.members == null || !state.members.Exists(m => m.id == LocalId)) return;

        var settings = new CreateRoomRequest(state.roomName, state.maxPlayers, state.rounds, state.isPrivate, "");
        if (waitingForOwner)
        {
            ownerId = senderId;
            Settings = settings;
            players.Clear();
            foreach (Member m in state.members) players.Add(ToPlayer(m));
            IsActive = true;
            waitingForOwner = false;
            return;
        }

        // Already inside: work out what changed.
        foreach (RoomPlayer gone in players.FindAll(p => !state.members.Exists(m => m.id == p.Id)))
        {
            players.Remove(gone);
            PlayerLeft?.Invoke(gone.Id, gone.Id == state.kickedId);
        }

        bool changed = settings.MaxPlayers != Settings.MaxPlayers || settings.MaxRounds != Settings.MaxRounds;
        Settings = settings;
        if (changed) SettingsChanged?.Invoke(settings); // before adding players, so there is room for them

        foreach (Member m in state.members)
        {
            if (Find(m.id) != null) continue;
            RoomPlayer player = ToPlayer(m);
            players.Add(player);
            PlayerJoined?.Invoke(player);
        }
    }

    private void OnPlayerDisconnected(int playerId)
    {
        if (!IsActive) return;
        if (!IsOwner)
        {
            if (playerId == ownerId) Close("The owner closed the room.");
            return; // the owner tells us about everyone else
        }
        if (players.RemoveAll(p => p.Id == playerId) == 0) return;
        PlayerLeft?.Invoke(playerId, false);
        SendState();
    }

    private void OnConnectionEnded(string reason)
    {
        if (waitingForOwner) { joinError = reason; waitingForOwner = false; }
        if (!IsActive) return; // we left on purpose
        IsActive = false;
        players.Clear();
        Closed?.Invoke(reason);
    }

    private async void Close(string reason)
    {
        Task leaving = Leave();
        Closed?.Invoke(reason);
        await leaving;
    }

    // ---------------------------------------------------------------- helpers
    private RoomPlayer Find(int id) => players.Find(p => p.Id == id);
    private RoomPlayer ToPlayer(Member m) => new(m.id, m.name, m.id == ownerId);

    private void Reject(int playerId, string reason) =>
        network.SendTo(playerId, Pack(new Message { type = MessageType.Reject, text = reason }));

    private void SendState(int kickedId = NoOne)
    {
        var state = new RoomState
        {
            roomName = Settings.RoomName,
            maxPlayers = Settings.MaxPlayers,
            rounds = Settings.MaxRounds,
            isPrivate = Settings.IsPrivate,
            kickedId = kickedId,
        };
        foreach (RoomPlayer p in players) state.members.Add(new Member { id = p.Id, name = p.Name });

        byte[] data = Pack(new Message { type = MessageType.State, state = state });
        foreach (RoomPlayer p in players) network.SendTo(p.Id, data); // SendTo skips yourself
        network.UpdateRoomInfo(Settings.MaxPlayers, Settings.MaxRounds, players.Count < Settings.MaxPlayers);
    }

    private byte[] Pack(Message message)
    {
        message.from = LocalId;
        return Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
    }
}
