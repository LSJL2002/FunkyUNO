using System;
using UnityEngine;

public static class PlayerProfile
{
    public const int MaxNameLength = 16;
    const string NameKey = "player_name";

    public static event Action<string> NameChanged;

    public static string Name
    {
        get
        {
            if (!PlayerPrefs.HasKey(NameKey))
            {
                PlayerPrefs.SetString(NameKey, "Player" + UnityEngine.Random.Range(1000, 10000));
                PlayerPrefs.Save();
            }
            return PlayerPrefs.GetString(NameKey);
        }
        set
        {
            string name = Clean(value);
            if (name.Length == 0 || name == Name) return;
            PlayerPrefs.SetString(NameKey, name);
            PlayerPrefs.Save();
            NameChanged?.Invoke(name);
        }
    }
    public static string Clean(string value)
    {
        string name = value?.Trim() ?? "";
        return name.Length > MaxNameLength ? name.Substring(0, MaxNameLength).TrimEnd() : name;
    }
}
