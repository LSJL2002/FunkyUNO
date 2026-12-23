using UnityEngine;

public enum LobbyScreenType
{
    MainScreen,
    CreateRoomScreen,
    JoinRoomScreen,
    SettingsScreen,
    VolumeScreen,
    WaitingRoomScreen,
}

public class LobbyScreenPresenter : MonoBehaviour
{
    [SerializeField] private LobbyScreenViewer view;
    [SerializeField] private bool openScreenOnStart = false;
    [SerializeField] private LobbyScreenType startScreen = LobbyScreenType.MainScreen;

    private LobbyScreenModel model;

    public bool HasScreenOpen => model.HasScreen;

    private void Awake()
    {
        model = new LobbyScreenModel();
    }

    private void Start()
    {
        if (openScreenOnStart)
            NavigateTo(startScreen);
        else
            UpdateView();
    }

    public void NavigateTo(string screenName, object data = null)
    {
        model.NavigateTo(screenName, data);
        UpdateView();
    }

    public void NavigateTo(LobbyScreenType screen)
    {
        NavigateTo(screen.ToString(), null);
    }

    public void NavigateBack()
    {
        if (!model.canGoBack)
            return;

        model.NavigateBack();
        UpdateView();
    }

    public void CloseAll()
    {
        model.Clear();
        UpdateView();
    }

    private void UpdateView()
    {
        NavigationData current = model.CurrentScreen;

        if (string.IsNullOrEmpty(current.ScreenName))
            view.HideAll();
        else
            view.ShowScreen(current.ScreenName);

        // Later:
        // view.UpdateScreen(current.ScreenName, current.Data);
    }
}
