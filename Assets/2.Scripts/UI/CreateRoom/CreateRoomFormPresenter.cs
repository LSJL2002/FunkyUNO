using System;
using UnityEngine;


public class CreateRoomFormPresenter : MonoBehaviour
{
    [SerializeField] private CreateRoomFormView view;

    public event Action<CreateRoomRequest> RoomRequested;

    private readonly CreateRoomFormModel model = new();

    private void OnEnable()
    {
        view.MinusClicked += OnMinus;
        view.PlusClicked += OnPlus;
        view.PlusRoundsClicked += OnPlusRounds;
        view.MinusRoundsClicked += OnMinusRounds;
        view.PrivacyClicked += OnPrivacy;
        view.CreateClicked += OnCreate;

        model.Reset();
        view.SetLimits(CreateRoomFormModel.MaxRoomNameLength, CreateRoomFormModel.MaxPasswordLength);
        view.SetRoomName(DefaultRoomName());
        view.ClearPassword();
        ShowStatus("", isError: false, busy: false);
        Refresh();
    }

    private void OnDisable()
    {
        view.MinusClicked -= OnMinus;
        view.PlusClicked -= OnPlus;
        view.PlusRoundsClicked -= OnPlusRounds;
        view.MinusRoundsClicked -= OnMinusRounds;
        view.PrivacyClicked -= OnPrivacy;
        view.CreateClicked -= OnCreate;
    }

    /// <summary>Show progress or an error from outside the form, and block CREATE while busy.</summary>
    public void ShowStatus(string message, bool isError, bool busy)
    {
        view.SetFeedback(message, isError);
        view.SetBusy(busy);
    }

    private void OnMinus() { model.DecreasePlayers(); Refresh(); }
    private void OnPlus() { model.IncreasePlayers(); Refresh(); }
    private void OnMinusRounds() { model.DecreaseRounds(); Refresh(); }
    private void OnPlusRounds() { model.IncreaseRounds(); Refresh(); }

    private void OnPrivacy(bool isPrivate)
    {
        model.SetPrivate(isPrivate);
        if (!isPrivate) view.ClearPassword();
        view.SetFeedback("");
        Refresh();
    }

    private void OnCreate()
    {
        string error = model.Validate(view.RoomName, view.Password, out CreateRoomRequest request);
        if (error != null)
        {
            view.SetFeedback(error);
            return;
        }

        view.SetFeedback("");
        Debug.Log($"[CreateRoom] Requested room {request}");
        RoomRequested?.Invoke(request);
    }

    private void Refresh()
    {
        view.SetPlayerCount(model.PlayerCount, model.CanDecreasePlayers, model.CanIncreasePlayers);
        view.SetRoundCount(model.RoundCount, model.CanDecreaseRounds, model.CanIncreaseRounds); 
        view.SetPrivate(model.IsPrivate);
    }

    private static string DefaultRoomName()
    {
        string name = $"{PlayerProfile.Name}'s Room";
        return name.Length <= CreateRoomFormModel.MaxRoomNameLength ? name : "My Room";
    }
}
