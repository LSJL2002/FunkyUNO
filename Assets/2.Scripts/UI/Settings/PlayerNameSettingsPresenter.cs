using UnityEngine;

public class PlayerNameSettingsPresenter : MonoBehaviour
{
    [SerializeField] private PlayerNameSettingsView view;

    private void OnEnable()
    {
        view.NameSubmitted += OnNameSubmitted;
        PlayerProfile.NameChanged += OnModelNameChanged;
        view.SetName(PlayerProfile.Name);
        view.SetFeedback("");
    }

    private void OnDisable()
    {
        view.NameSubmitted -= OnNameSubmitted;
        PlayerProfile.NameChanged -= OnModelNameChanged;
    }

    private void OnNameSubmitted(string typed)
    {
        string cleaned = PlayerProfile.Clean(typed);
        if (cleaned.Length == 0)
        {
            view.SetName(PlayerProfile.Name); // put the old name back
            view.SetFeedback("Your name can't be empty.", isError: true);
            return;
        }

        if (cleaned == PlayerProfile.Name)
        {
            view.SetName(cleaned);
            return;
        }

        PlayerProfile.Name = cleaned;
        view.SetFeedback("Saved!");
    }

    private void OnModelNameChanged(string newName)
    {
        view.SetName(newName);
    }
}
