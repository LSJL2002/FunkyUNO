using System;
using System.Collections.Generic;
using UnityEngine;

public class JoinRoomPresenter : MonoBehaviour
{
    [SerializeField] private JoinRoomView view;

    public event Action Opened;
    public event Action<LobbyRoom, string> JoinRequested; // room, password (empty for open rooms)

    private readonly JoinRoomModel model = new();
    private bool busy;

    private void OnEnable()
    {
        view.JoinClicked += OnJoin;
        view.PasswordSubmitted += OnPassword;
        view.PasswordCancelled += OnPasswordCancelled;

        model.CancelPassword();
        view.HidePassword();
        ShowStatus("", isError: false, busy: false);
        Opened?.Invoke();
    }

    private void OnDisable()
    {
        view.JoinClicked -= OnJoin;
        view.PasswordSubmitted -= OnPassword;
        view.PasswordCancelled -= OnPasswordCancelled;
    }

    public void SetRooms(IReadOnlyList<LobbyRoom> rooms)
    {
        model.SetRooms(rooms);
        if (isActiveAndEnabled) view.SetRooms(model.Rooms, busy);
    }

    /// Show progress or an error, and block the JOIN buttons while busy.
    public void ShowStatus(string message, bool isError, bool busy)
    {
        this.busy = busy;
        view.SetFeedback(message, isError);
        view.SetRooms(model.Rooms, busy);
    }

    private void OnJoin(string roomId)
    {
        if (busy || !model.TryFind(roomId, out LobbyRoom room)) return;
        if (room.IsLocked)
        {
            model.AskPassword(room);
            view.ShowPassword(room.Name);
        }
        else JoinRequested?.Invoke(room, "");
    }

    private void OnPassword(string password)
    {
        if (busy || model.PasswordRoom is not LobbyRoom room) return;
        OnPasswordCancelled(); // close the box
        JoinRequested?.Invoke(room, password);
    }

    private void OnPasswordCancelled()
    {
        model.CancelPassword();
        view.HidePassword();
    }
}
