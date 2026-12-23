using System;
using System.Collections.Generic;
using UnityEngine;

public class WaitingRoomPresenter : MonoBehaviour
{
    [SerializeField] private WaitingRoomView view;

    public event Action<int> KickRequested;         // player id
    public event Action<int, int> SettingsChanged;  // max players, rounds
    public event Action<string> MessageSent;
    public event Action LeaveRequested;

    private readonly WaitingRoomModel model = new();

    private void OnEnable()
    {
        view.LeaveClicked += OnLeave;
        view.MinusClicked += OnMinus;
        view.PlusClicked += OnPlus;
        view.MinusRoundsClicked += OnMinusRounds;
        view.PlusRoundsClicked += OnPlusRounds;
        view.KickClicked += OnKick;
        view.MessageSubmitted += OnMessage;

        view.SetMessageLimit(WaitingRoomModel.MaxMessageLength);
        view.ClearChatInput();
        Refresh();
    }

    private void OnDisable()
    {
        view.LeaveClicked -= OnLeave;
        view.MinusClicked -= OnMinus;
        view.PlusClicked -= OnPlus;
        view.MinusRoundsClicked -= OnMinusRounds;
        view.PlusRoundsClicked -= OnPlusRounds;
        view.KickClicked -= OnKick;
        view.MessageSubmitted -= OnMessage;
    }

    // called from outside
    public void OpenAsOwner(CreateRoomRequest request, int ownerId)
    {
        model.Open(request, new[] { new RoomPlayer(ownerId, PlayerProfile.Name, true) }, ownerId);
        model.AddSystemMessage("Room created. Waiting for players...");
        Refresh();
    }

    public void OpenAsJoiner(CreateRoomRequest request, IEnumerable<RoomPlayer> playersInRoom, int localId)
    {
        model.Open(request, playersInRoom, localId);
        model.AddSystemMessage("You joined the room.");
        Refresh();
    }

    public void PlayerJoined(int id, string playerName) { if (model.AddPlayer(id, playerName)) Refresh(); }
    public void PlayerLeft(int id, bool kicked) { if (model.RemovePlayer(id, kicked)) Refresh(); }
    public void ReceiveMessage(int senderId, string text) { if (model.AddMessage(senderId, text) != null) Refresh(); }
    public void ReceiveSettings(CreateRoomRequest request) { model.ApplySettings(request); Refresh(); }

    // Buttons
    private void OnLeave() => LeaveRequested?.Invoke();
    private void OnMinus() { model.DecreasePlayers(); OnSettingsChanged(); }
    private void OnPlus() { model.IncreasePlayers(); OnSettingsChanged(); }
    private void OnMinusRounds() { model.DecreaseRounds(); OnSettingsChanged(); }
    private void OnPlusRounds() { model.IncreaseRounds(); OnSettingsChanged(); }

    private void OnSettingsChanged()
    {
        Refresh();
        SettingsChanged?.Invoke(model.MaxPlayers, model.MaxRounds);
    }

    private void OnKick(int playerId)
    {
        RoomPlayer player = model.Find(playerId);
        if (player == null || !model.CanKick(player)) return;
        model.RemovePlayer(playerId, kicked: true);
        Refresh();
        KickRequested?.Invoke(playerId);
    }

    private void OnMessage(string text)
    {
        string sent = model.AddLocalMessage(text);
        if (sent == null) return;
        Refresh();
        MessageSent?.Invoke(sent);
    }

    private void Refresh()
    {
        view.SetRoomName(model.RoomName);
        view.SetOwnerControls(model.IsLocalOwner);
        view.SetPlayerCount(model.MaxPlayers, model.CanDecreasePlayers, model.CanIncreasePlayers);
        view.SetRoundCount(model.MaxRounds, model.CanDecreaseRounds, model.CanIncreaseRounds);
        view.SetPlayers(model);
        view.SetMessages(model.Messages);
    }
}
