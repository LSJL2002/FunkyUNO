using System;
using System.Collections.Generic;
using UnityEngine;

public class LobbyScreenViewer : MonoBehaviour
{
    [Serializable]
    private struct ScreenEntry
    {
        public LobbyScreenType type;
        public GameObject root;
    }

    [SerializeField] private List<ScreenEntry> screenList = new();
    [SerializeField] private GameObject overlay;

    private readonly Dictionary<string, GameObject> screens = new();

    private void Awake()
    {
        foreach (var entry in screenList)
        {
            string key = entry.type.ToString();
            if (entry.root == null)
                Debug.LogWarning($"Screen '{key}' has no GameObject assigned.", this);
            else if (!screens.TryAdd(key, entry.root))
                Debug.LogWarning($"Screen '{key}' is listed twice.", this);
        }
        HideAll();
    }

    public void ShowScreen(string screenName)
    {
        HideAll();
        if (screens.TryGetValue(screenName, out GameObject screenToShow))
        {
            screenToShow.SetActive(true);
            overlay.SetActive(true);
        }
        else
            Debug.LogWarning($"Screen '{screenName}' not found.", this);
    }

    public void HideAll()
    {
        foreach (var screen in screens.Values)
            screen.SetActive(false);
        if (overlay) overlay.SetActive(false);
    }
}
