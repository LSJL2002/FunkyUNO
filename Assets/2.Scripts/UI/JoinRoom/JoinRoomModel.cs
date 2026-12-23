using System.Collections.Generic;

public class JoinRoomModel
{
    private readonly List<LobbyRoom> rooms = new();

    public IReadOnlyList<LobbyRoom> Rooms => rooms;
    public LobbyRoom? PasswordRoom { get; private set; }

    public void SetRooms(IReadOnlyList<LobbyRoom> newRooms)
    {
        rooms.Clear();
        rooms.AddRange(newRooms);
        rooms.Sort((a, b) => a.CanJoin != b.CanJoin
            ? (a.CanJoin ? -1 : 1)
            : string.CompareOrdinal(a.Name + a.Id, b.Name + b.Id));
    }

    public bool TryFind(string id, out LobbyRoom room)
    {
        int index = rooms.FindIndex(r => r.Id == id);
        room = index >= 0 ? rooms[index] : default;
        return index >= 0;
    }

    public void AskPassword(LobbyRoom room) => PasswordRoom = room;
    public void CancelPassword() => PasswordRoom = null;
}
