using UnityEngine;

//Contorls the flow of the waiting room and the lobby screens that lead to it. It listens to the NetworkManager and RoomSession, and tells the UI what to show.
public class RoomFlow : MonoBehaviour
{
    [SerializeField] private LobbyScreenPresenter navigation;
    [SerializeField] private CreateRoomFormPresenter createRoom;
    [SerializeField] private JoinRoomPresenter joinRoom;
    [SerializeField] private WaitingRoomPresenter waitingRoom;

    private NetworkManager network;
    private RoomSession room;
    private string closedReason = ""; // why the last room ended, shown on the Join screen

    private void Start()
    {
        network = NetworkManager.Instance;
        if (network == null)
        {
            Debug.LogError("RoomFlow needs a NetworkManager in the scene.", this);
            return;
        }
        room = network.Room;

        createRoom.RoomRequested += OnCreateRequested;
        joinRoom.JoinRequested += OnJoinRequested;
        joinRoom.Opened += OnJoinScreenOpened;
        network.RoomListUpdated += joinRoom.SetRooms;
        joinRoom.SetRooms(network.Rooms);

        waitingRoom.LeaveRequested += OnLeaveRequested;
        waitingRoom.KickRequested += room.Kick;
        waitingRoom.SettingsChanged += room.ChangeSettings;
        waitingRoom.MessageSent += room.SendChat;

        room.PlayerJoined += OnPlayerJoined;
        room.PlayerLeft += waitingRoom.PlayerLeft;
        room.SettingsChanged += waitingRoom.ReceiveSettings;
        room.ChatReceived += waitingRoom.ReceiveMessage;
        room.Closed += OnRoomClosed;
    }

    private void OnDestroy()
    {
        if (room == null) return;
        // The NetworkManager outlives this scene, so let go of it.
        network.RoomListUpdated -= joinRoom.SetRooms;
        room.PlayerJoined -= OnPlayerJoined;
        room.PlayerLeft -= waitingRoom.PlayerLeft;
        room.SettingsChanged -= waitingRoom.ReceiveSettings;
        room.ChatReceived -= waitingRoom.ReceiveMessage;
        room.Closed -= OnRoomClosed;
    }

    private async void OnCreateRequested(CreateRoomRequest request)
    {
        createRoom.ShowStatus("Creating room...", isError: false, busy: true);
        string error = await room.Create(request);
        if (this == null) return;

        if (error != null) createRoom.ShowStatus(error, isError: true, busy: false);
        else if (!createRoom.isActiveAndEnabled) await room.Leave(); // closed the form while waiting
        else
        {
            waitingRoom.OpenAsOwner(request, room.LocalId);
            ShowWaitingRoom();
        }
    }

    private async void OnJoinRequested(LobbyRoom target, string password)
    {
        joinRoom.ShowStatus("Joining room...", isError: false, busy: true);
        string error = await room.Join(target.Id, password);
        if (this == null) return;

        if (error != null) joinRoom.ShowStatus(error, isError: true, busy: false);
        else if (!joinRoom.isActiveAndEnabled) await room.Leave();
        else
        {
            waitingRoom.OpenAsJoiner(room.Settings, room.Players, room.LocalId);
            ShowWaitingRoom();
        }
    }

    private async void OnJoinScreenOpened()
    {
        if (network.State != NetworkState.Offline && network.State != NetworkState.ConnectingToLobby) return;
        string messageAfter = closedReason;
        joinRoom.ShowStatus("Connecting...", isError: false, busy: false);
        bool connected = network.State == NetworkState.ConnectingToLobby || await network.JoinLobby();
        while (network != null && network.State == NetworkState.ConnectingToLobby) await Awaitable.NextFrameAsync();
        if (network == null) return;
        if (!connected || network.State == NetworkState.Offline) messageAfter = "Couldn't connect. Check your internet and reopen this screen.";
        if (this != null) joinRoom.ShowStatus(messageAfter, isError: true, busy: false);
    }

    private async void OnLeaveRequested()
    {
        navigation.CloseAll();
        await room.Leave();
    }

    private void OnRoomClosed(string reason)
    {
        closedReason = reason;
        navigation.CloseAll();
        navigation.NavigateTo(LobbyScreenType.JoinRoomScreen);
        joinRoom.ShowStatus(reason, isError: true, busy: false);
        closedReason = "";
    }

    private void OnPlayerJoined(RoomPlayer player) => waitingRoom.PlayerJoined(player.Id, player.Name);

    private void ShowWaitingRoom()
    {
        navigation.CloseAll(); // so leaving goes to the lobby, not back to the form
        navigation.NavigateTo(LobbyScreenType.WaitingRoomScreen);
    }
}
