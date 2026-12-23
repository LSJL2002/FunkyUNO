public readonly struct CreateRoomRequest
{
    public readonly string RoomName;
    public readonly int MaxPlayers;
    public readonly int MaxRounds;
    public readonly bool IsPrivate;
    public readonly string Password; // empty for public rooms

    public CreateRoomRequest(string roomName, int maxPlayers, int maxRounds, bool isPrivate, string password)
    {
        RoomName = roomName;
        MaxPlayers = maxPlayers;
        MaxRounds = maxRounds;
        IsPrivate = isPrivate;
        Password = password;
    }

    public override string ToString() =>
        $"'{RoomName}', {MaxPlayers} players, {MaxRounds} rounds, {(IsPrivate ? "private" : "public")}";
}

public class CreateRoomFormModel
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 4;
    public const int minRounds = 3;
    public const int MaxRounds = 8;
    public const int DefaultPlayers = 2;
    public const int MaxRoomNameLength = 20;
    public const int MinPasswordLength = 4;
    public const int MaxPasswordLength = 16;

    public int PlayerCount { get; private set; } = DefaultPlayers;
    public int RoundCount { get; private set; } = minRounds;
    public bool IsPrivate { get; private set; }
    public bool CanDecreasePlayers => PlayerCount > MinPlayers;
    public bool CanIncreasePlayers => PlayerCount < MaxPlayers;
    public bool CanDecreaseRounds => RoundCount > minRounds;
    public bool CanIncreaseRounds => RoundCount < MaxRounds;

    public void Reset()
    {
        PlayerCount = DefaultPlayers;
        RoundCount = minRounds;
        IsPrivate = false;
    }

    /// <summary>Start from a room that was already created (used by the waiting room).</summary>
    public void Load(CreateRoomRequest request)
    {
        PlayerCount = request.MaxPlayers;
        RoundCount = request.MaxRounds;
        IsPrivate = request.IsPrivate;
    }

    public void IncreasePlayers() { if (CanIncreasePlayers) PlayerCount++; }
    public void DecreasePlayers() { if (CanDecreasePlayers) PlayerCount--; }
    public void IncreaseRounds() { if (CanIncreaseRounds) RoundCount++; }
    public void DecreaseRounds() { if (CanDecreaseRounds) RoundCount--; }
    public void SetPrivate(bool isPrivate) => IsPrivate = isPrivate;

    public string Validate(string roomName, string password, out CreateRoomRequest request)
    {
        request = default;
        string name = roomName?.Trim() ?? "";
        if (name.Length == 0) return "Give your room a name.";
        if (name.Length > MaxRoomNameLength) return $"Room names can be up to {MaxRoomNameLength} characters.";

        string pass = IsPrivate ? (password ?? "") : "";
        if (IsPrivate && pass.Length < MinPasswordLength)
            return $"Private rooms need a password of at least {MinPasswordLength} characters.";
        if (pass.Length > MaxPasswordLength) return $"Passwords can be up to {MaxPasswordLength} characters.";

        request = new CreateRoomRequest(name, PlayerCount, RoundCount, IsPrivate, pass);
        return null;
    }
}
