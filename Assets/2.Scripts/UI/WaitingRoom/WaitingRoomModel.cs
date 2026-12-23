using System.Collections.Generic;

public class RoomPlayer
{
    public readonly int Id;
    public readonly string Name;
    public readonly bool IsOwner;

    public RoomPlayer(int id, string name, bool isOwner)
    {
        Id = id;
        Name = name;
        IsOwner = isOwner;
    }
}

public readonly struct ChatMessage
{
    public readonly string Sender; // empty for system messages ("Alex joined")
    public readonly string Text;
    public readonly bool FromOwner;

    public bool IsSystem => string.IsNullOrEmpty(Sender);

    public ChatMessage(string sender, string text, bool fromOwner)
    {
        Sender = sender;
        Text = text;
        FromOwner = fromOwner;
    }
}
public class WaitingRoomModel
{
    public const int MaxMessageLength = 120;
    private const int MaxMessages = 50;

    private readonly CreateRoomFormModel settings = new();
    private readonly List<RoomPlayer> players = new();
    private readonly List<ChatMessage> messages = new();
    private int localPlayerId;

    public string RoomName { get; private set; } = "";
    public IReadOnlyList<RoomPlayer> Players => players;
    public IReadOnlyList<ChatMessage> Messages => messages;

    public int MaxPlayers => settings.PlayerCount;
    public int MaxRounds => settings.RoundCount;
    public bool IsFull => players.Count >= MaxPlayers;
    public bool IsLocalOwner => Find(localPlayerId)?.IsOwner ?? false;

    // Only the owner can change settings, and never below the number of players already here.
    public bool CanDecreasePlayers => IsLocalOwner && settings.CanDecreasePlayers && MaxPlayers > players.Count;
    public bool CanIncreasePlayers => IsLocalOwner && settings.CanIncreasePlayers;
    public bool CanDecreaseRounds => IsLocalOwner && settings.CanDecreaseRounds;
    public bool CanIncreaseRounds => IsLocalOwner && settings.CanIncreaseRounds;

    public void Open(CreateRoomRequest request, IEnumerable<RoomPlayer> playersInRoom, int localId)
    {
        RoomName = request.RoomName;
        settings.Load(request);
        players.Clear();
        players.AddRange(playersInRoom);
        messages.Clear();
        localPlayerId = localId;
    }

    public void IncreasePlayers() { if (CanIncreasePlayers) settings.IncreasePlayers(); }
    public void DecreasePlayers() { if (CanDecreasePlayers) settings.DecreasePlayers(); }
    public void IncreaseRounds() { if (CanIncreaseRounds) settings.IncreaseRounds(); }
    public void DecreaseRounds() { if (CanDecreaseRounds) settings.DecreaseRounds(); }

    public void ApplySettings(CreateRoomRequest request) => settings.Load(request);

    public RoomPlayer Find(int id) => players.Find(p => p.Id == id);
    public bool IsLocal(RoomPlayer player) => player.Id == localPlayerId;
    public bool CanKick(RoomPlayer player) => IsLocalOwner && !player.IsOwner;

    public bool AddPlayer(int id, string name)
    {
        if (IsFull || Find(id) != null) return false;
        players.Add(new RoomPlayer(id, name, false));
        AddSystemMessage($"{name} joined the room.");
        return true;
    }

    public bool RemovePlayer(int id, bool kicked)
    {
        RoomPlayer player = Find(id);
        if (player == null) return false;
        players.Remove(player);
        AddSystemMessage(kicked ? $"{player.Name} was kicked." : $"{player.Name} left the room.");
        return true;
    }

    public string AddMessage(int senderId, string text)
    {
        RoomPlayer sender = Find(senderId);
        string clean = text?.Replace('\n', ' ').Replace('\r', ' ').Trim() ?? "";
        if (sender == null || clean.Length == 0) return null;
        if (clean.Length > MaxMessageLength) clean = clean.Substring(0, MaxMessageLength);
        Add(new ChatMessage(sender.Name, clean, sender.IsOwner));
        return clean;
    }

    public string AddLocalMessage(string text) => AddMessage(localPlayerId, text);
    public void AddSystemMessage(string text) => Add(new ChatMessage("", text, false));

    private void Add(ChatMessage message)
    {
        messages.Add(message);
        if (messages.Count > MaxMessages) messages.RemoveAt(0);
    }
}
