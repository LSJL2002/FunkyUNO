using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class JoinRoomView : MonoBehaviour
{
    [Header("Room list")]
    [SerializeField] private RoomRowView rowTemplate;
    [SerializeField] private Transform rowParent;
    [SerializeField] private GameObject emptyMessage;
    [SerializeField] private TMP_Text feedbackText;

    [Header("Password box (for locked rooms)")]
    [SerializeField] private GameObject passwordPanel;
    [SerializeField] private TMP_Text passwordTitle;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private Button passwordJoinButton;
    [SerializeField] private Button passwordCancelButton;

    public event Action<string> JoinClicked;        // room id
    public event Action<string> PasswordSubmitted;
    public event Action PasswordCancelled;

    private readonly List<RoomRowView> rows = new();

    private void Awake()
    {
        passwordInput.characterLimit = CreateRoomFormModel.MaxPasswordLength;
        passwordJoinButton.onClick.AddListener(() => PasswordSubmitted?.Invoke(passwordInput.text));
        passwordInput.onSubmit.AddListener(text => PasswordSubmitted?.Invoke(text));
        passwordCancelButton.onClick.AddListener(() => PasswordCancelled?.Invoke());
    }

    public void SetRooms(IReadOnlyList<LobbyRoom> rooms, bool busy)
    {
        while (rows.Count < rooms.Count)
        {
            RoomRowView row = Instantiate(rowTemplate, rowParent);
            row.JoinClicked += id => JoinClicked?.Invoke(id);
            rows.Add(row);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            if (i < rooms.Count) rows[i].Show(rooms[i], busy);
            else rows[i].Hide();
        }
        emptyMessage.SetActive(rooms.Count == 0);
    }

    public void ShowPassword(string roomName)
    {
        passwordTitle.text = $"Password for {roomName}";
        passwordInput.SetTextWithoutNotify("");
        passwordPanel.SetActive(true);
        passwordInput.ActivateInputField();
    }

    public void HidePassword() => passwordPanel.SetActive(false);

    public void SetFeedback(string message, bool isError)
    {
        feedbackText.text = message;
        feedbackText.color = isError ? new Color32(0xFF, 0x40, 0x57, 0xFF) : new Color32(0x6B, 0x5A, 0x8C, 0xFF);
    }
}
