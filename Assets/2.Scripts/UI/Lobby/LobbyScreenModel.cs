using System.Collections.Generic;

public struct NavigationData
{
    public string ScreenName;
    public object Data;

    public NavigationData(string screenName, object data = null)
    {
        ScreenName = screenName;
        Data = data;
    }
}

public class LobbyScreenModel
{
    private readonly Stack<NavigationData> navigationStack = new();
    public NavigationData CurrentScreen => navigationStack.Count > 0 ? navigationStack.Peek() : default;

    public bool HasScreen => navigationStack.Count > 0;

    public bool canGoBack => navigationStack.Count > 0;

    public void NavigateTo(string screenName, object data = null)
    {
        if (navigationStack.Count > 0 && navigationStack.Peek().ScreenName == screenName)
            navigationStack.Pop();
        navigationStack.Push(new NavigationData(screenName, data));
    }

    public void NavigateBack()
    {
        if (canGoBack)
            navigationStack.Pop();
    }

    public void Clear()
    {
        navigationStack.Clear();
    }
}
