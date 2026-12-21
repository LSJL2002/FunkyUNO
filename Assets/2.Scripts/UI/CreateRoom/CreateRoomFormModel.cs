public readonly struct CreateRoomRequest
{
    public readonly string RoomName;
    public readonly int MaxPlayers;
    public readonly bool IsPrivate;
    public readonly string Password; // empty for public rooms

    public CreateRoomRequest(string roomName, int maxPlayers, bool isPrivate, string password)
    {
        RoomName = roomName;
        MaxPlayers = maxPlayers;
        IsPrivate = isPrivate;
        Password = password;
    }

    public override string ToString() =>
        $"'{RoomName}', {MaxPlayers} players, {(IsPrivate ? "private" : "public")}";
}

public class CreateRoomFormModel
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 4;
    public const int DefaultPlayers = 2;
    public const int MaxRoomNameLength = 20;
    public const int MinPasswordLength = 4;
    public const int MaxPasswordLength = 16;

    public int PlayerCount { get; private set; } = DefaultPlayers;
    public bool IsPrivate { get; private set; }

    public bool CanDecrease => PlayerCount > MinPlayers;
    public bool CanIncrease => PlayerCount < MaxPlayers;

    public void Reset()
    {
        PlayerCount = DefaultPlayers;
        IsPrivate = false;
    }

    public void Increase() { if (CanIncrease) PlayerCount++; }
    public void Decrease() { if (CanDecrease) PlayerCount--; }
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

        request = new CreateRoomRequest(name, PlayerCount, IsPrivate, pass);
        return null;
    }
}
