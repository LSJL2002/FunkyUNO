using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class PlayerNameLabel : MonoBehaviour
{
    [Tooltip("{0} is replaced by the name, e.g. \"Hi, {0}!\"")]
    [SerializeField] private string format = "{0}";

    private TMP_Text label;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        PlayerProfile.NameChanged += Show;
        Show(PlayerProfile.Name);
    }

    private void OnDisable()
    {
        PlayerProfile.NameChanged -= Show;
    }

    private void Show(string playerName)
    {
        label.text = string.Format(format, playerName);
    }
}
