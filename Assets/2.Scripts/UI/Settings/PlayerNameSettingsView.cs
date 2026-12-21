using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerNameSettingsView : MonoBehaviour
{
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private Button saveButton;
    [Tooltip("Optional: small text under the field for 'Saved!' / errors.")]
    [SerializeField] private TMP_Text feedbackText;

    public event Action<string> NameSubmitted;

    private void Awake()
    {
        nameInput.characterLimit = PlayerProfile.MaxNameLength;
        nameInput.onEndEdit.AddListener(text => NameSubmitted?.Invoke(text));
        if (saveButton) saveButton.onClick.AddListener(() => NameSubmitted?.Invoke(nameInput.text));
    }

    public void SetName(string playerName)
    {
        nameInput.SetTextWithoutNotify(playerName);
    }

    public void SetFeedback(string message, bool isError = false)
    {
        if (!feedbackText) return;
        feedbackText.text = message;
        feedbackText.color = isError ? new Color32(0xFF, 0x40, 0x57, 0xFF) : new Color32(0x13, 0x9A, 0x4A, 0xFF);
    }
}
