using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class WaitingRoomView : MonoBehaviour
{
    [SerializeField] private TMP_Text roomNameText;
    [SerializeField] private Button leaveButton;

    [Header("Player list")]
    [SerializeField] private TMP_Text playersLabel;
    [SerializeField] private List<PlayerSlotView> slots = new();

    [Header("Players")]
    [SerializeField] private TMP_Text playerCountText;
    [SerializeField] private Button minusButton;
    [SerializeField] private Button plusButton;

    [Header("Rounds")]
    [SerializeField] private TMP_Text roundCountText;
    [SerializeField] private Button minusRoundsButton;
    [SerializeField] private Button plusRoundsButton;

    [Header("Chat")]
    [SerializeField] private ScrollRect chatScroll;
    [SerializeField] private TMP_Text chatText;
    [SerializeField] private TMP_InputField chatInput;
    [SerializeField] private Button sendButton;

    public event Action LeaveClicked;
    public event Action MinusClicked;
    public event Action PlusClicked;
    public event Action MinusRoundsClicked;
    public event Action PlusRoundsClicked;
    public event Action<int> KickClicked;
    public event Action<string> MessageSubmitted;

    private void Awake()
    {
        leaveButton.onClick.AddListener(() => LeaveClicked?.Invoke());
        minusButton.onClick.AddListener(() => MinusClicked?.Invoke());
        plusButton.onClick.AddListener(() => PlusClicked?.Invoke());
        minusRoundsButton.onClick.AddListener(() => MinusRoundsClicked?.Invoke());
        plusRoundsButton.onClick.AddListener(() => PlusRoundsClicked?.Invoke());
        sendButton.onClick.AddListener(SubmitMessage);
        chatInput.onSubmit.AddListener(_ => SubmitMessage());
        foreach (PlayerSlotView slot in slots)
            slot.KickClicked += id => KickClicked?.Invoke(id);
    }

    private void SubmitMessage()
    {
        MessageSubmitted?.Invoke(chatInput.text);
        chatInput.text = "";
        chatInput.ActivateInputField();
    }

    public void SetRoomName(string roomName) => roomNameText.text = Escape(roomName);
    public void SetMessageLimit(int maxLength) => chatInput.characterLimit = maxLength;
    public void ClearChatInput() => chatInput.SetTextWithoutNotify("");

    public void SetOwnerControls(bool isOwner)
    {
        minusButton.gameObject.SetActive(isOwner);
        plusButton.gameObject.SetActive(isOwner);
        minusRoundsButton.gameObject.SetActive(isOwner);
        plusRoundsButton.gameObject.SetActive(isOwner);
    }

    public void SetPlayerCount(int count, bool canDecrease, bool canIncrease)
    {
        playerCountText.text = count.ToString();
        minusButton.interactable = canDecrease;
        plusButton.interactable = canIncrease;
    }

    public void SetRoundCount(int count, bool canDecrease, bool canIncrease)
    {
        roundCountText.text = count.ToString();
        minusRoundsButton.interactable = canDecrease;
        plusRoundsButton.interactable = canIncrease;
    }

    public void SetPlayers(WaitingRoomModel room)
    {
        playersLabel.text = $"Players {room.Players.Count}/{room.MaxPlayers}";
        for (int i = 0; i < slots.Count; i++)
        {
            if (i < room.Players.Count)
            {
                RoomPlayer player = room.Players[i];
                string shownName = Escape(player.Name) + (room.IsLocal(player) ? " (you)" : "");
                slots[i].ShowPlayer(player.Id, shownName, player.IsOwner, room.CanKick(player));
            }
            else if (i < room.MaxPlayers) slots[i].ShowEmpty();
            else slots[i].Hide();
        }
    }

    public void SetMessages(IReadOnlyList<ChatMessage> messages)
    {
        var text = new StringBuilder();
        foreach (ChatMessage message in messages)
        {
            if (text.Length > 0) text.Append('\n');
            if (message.IsSystem)
                text.Append("<color=#6B5A8C><i>").Append(Escape(message.Text)).Append("</i></color>");
            else
                text.Append(message.FromOwner ? "<color=#D95E00>" : "<color=#5626C0>")
                    .Append(Escape(message.Sender)).Append(":</color> ").Append(Escape(message.Text));
        }
        chatText.text = text.ToString();

        LayoutRebuilder.ForceRebuildLayoutImmediate(chatText.rectTransform);
        chatScroll.verticalNormalizedPosition = 0f;
    }

    private static string Escape(string text) => text.Replace("<", "<noparse><</noparse>");
}
