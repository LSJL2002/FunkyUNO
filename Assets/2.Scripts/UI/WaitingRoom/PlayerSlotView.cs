using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerSlotView : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private GameObject ownerIcon;
    [SerializeField] private Button kickButton;

    public event Action<int> KickClicked;

    private int playerId;

    private void Awake()
    {
        kickButton.onClick.AddListener(() => KickClicked?.Invoke(playerId));
    }

    public void ShowPlayer(int id, string playerName, bool isOwner, bool canKick)
    {
        playerId = id;
        gameObject.SetActive(true);
        group.alpha = 1f;
        nameText.text = playerName;
        ownerIcon.SetActive(isOwner);
        kickButton.gameObject.SetActive(canKick);
    }

    public void ShowEmpty()
    {
        gameObject.SetActive(true);
        group.alpha = 0.5f;
        nameText.text = "Waiting for player...";
        ownerIcon.SetActive(false);
        kickButton.gameObject.SetActive(false);
    }

    public void Hide() => gameObject.SetActive(false);
}
