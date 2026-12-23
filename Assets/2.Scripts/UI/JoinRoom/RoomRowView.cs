using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class RoomRowView : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text detailsText;
    [SerializeField] private TMP_Text playersText;
    [SerializeField] private GameObject lockIcon;
    [SerializeField] private Button joinButton;
    [SerializeField] private TMP_Text joinLabel;

    public event Action<string> JoinClicked;

    private string roomId;

    private void Awake()
    {
        joinButton.onClick.AddListener(() => JoinClicked?.Invoke(roomId));
    }

    public void Show(LobbyRoom room, bool busy)
    {
        roomId = room.Id;
        gameObject.SetActive(true);
        nameText.text = room.Name; // rich text is off on these labels
        detailsText.text = $"Owner: {room.HostName}   Rounds: {room.Rounds}";
        playersText.text = $"{room.PlayerCount}/{room.MaxPlayers}";
        lockIcon.SetActive(room.IsLocked);
        joinLabel.text = room.CanJoin ? "JOIN" : "FULL";
        joinButton.interactable = room.CanJoin && !busy;
        group.alpha = room.CanJoin ? 1f : 0.6f;
    }

    public void Hide() => gameObject.SetActive(false);
}
