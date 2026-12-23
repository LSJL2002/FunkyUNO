using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CreateRoomFormView : MonoBehaviour
{
    [Header("Room name")]
    [SerializeField] private TMP_InputField roomNameInput;

    [Header("Players")]
    [SerializeField] private TMP_Text playerCountText;
    [SerializeField] private Button minusButton;
    [SerializeField] private Button plusButton;
    [Header ("Rounds")]
    [SerializeField] private TMP_Text roundCountText;
    [SerializeField] private Button minusRoundsButton;
    [SerializeField] private Button plusRoundsButton;

    [Header("Public / Private")]
    [SerializeField] private Button publicButton;
    [SerializeField] private Button privateButton;
    [SerializeField] private Sprite publicSelectedSprite;
    [SerializeField] private Sprite privateSelectedSprite;
    [SerializeField] private Sprite unselectedSprite;

    [Header("Password (shown for private rooms)")]
    [SerializeField] private GameObject passwordRow;
    [SerializeField] private TMP_InputField passwordInput;

    [Header("Create")]
    [SerializeField] private Button createButton;
    [SerializeField] private TMP_Text feedbackText;

    public event Action MinusClicked;
    public event Action PlusClicked;
    public event Action MinusRoundsClicked;
    public event Action PlusRoundsClicked;
    public event Action<bool> PrivacyClicked; // true = private
    public event Action CreateClicked;

    public string RoomName => roomNameInput.text;
    public string Password => passwordInput.text;

    private void Awake()
    {
        minusButton.onClick.AddListener(() => MinusClicked?.Invoke());
        plusButton.onClick.AddListener(() => PlusClicked?.Invoke());
        minusRoundsButton.onClick.AddListener(() => MinusRoundsClicked?.Invoke());
        plusRoundsButton.onClick.AddListener(() => PlusRoundsClicked?.Invoke());
        publicButton.onClick.AddListener(() => PrivacyClicked?.Invoke(false));
        privateButton.onClick.AddListener(() => PrivacyClicked?.Invoke(true));
        createButton.onClick.AddListener(() => CreateClicked?.Invoke());
        roomNameInput.onSubmit.AddListener(_ => CreateClicked?.Invoke());
        passwordInput.onSubmit.AddListener(_ => CreateClicked?.Invoke());
    }

    public void SetLimits(int maxNameLength, int maxPasswordLength)
    {
        roomNameInput.characterLimit = maxNameLength;
        passwordInput.characterLimit = maxPasswordLength;
    }

    public void SetRoomName(string roomName) => roomNameInput.SetTextWithoutNotify(roomName);
    public void ClearPassword() => passwordInput.SetTextWithoutNotify("");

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

    public void SetPrivate(bool isPrivate)
    {
        ((Image)publicButton.targetGraphic).sprite = isPrivate ? unselectedSprite : publicSelectedSprite;
        ((Image)privateButton.targetGraphic).sprite = isPrivate ? privateSelectedSprite : unselectedSprite;
        passwordRow.SetActive(isPrivate);
    }

    public void SetBusy(bool busy) => createButton.interactable = !busy;

    public void SetFeedback(string message, bool isError = true)
    {
        if (!feedbackText) return;
        feedbackText.text = message;
        feedbackText.color = isError ? new Color32(0xFF, 0x40, 0x57, 0xFF) : new Color32(0x13, 0x9A, 0x4A, 0xFF);
    }
}
