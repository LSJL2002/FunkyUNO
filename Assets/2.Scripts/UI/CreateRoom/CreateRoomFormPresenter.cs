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
        view.PrivacyClicked += OnPrivacy;
        view.CreateClicked += OnCreate;

        model.Reset();
        view.SetLimits(CreateRoomFormModel.MaxRoomNameLength, CreateRoomFormModel.MaxPasswordLength);
        view.SetRoomName(DefaultRoomName());
        view.ClearPassword();
        view.SetFeedback("");
        Refresh();
    }

    private void OnDisable()
    {
        view.MinusClicked -= OnMinus;
        view.PlusClicked -= OnPlus;
        view.PrivacyClicked -= OnPrivacy;
        view.CreateClicked -= OnCreate;
    }

    private void OnMinus() { model.Decrease(); Refresh(); }
    private void OnPlus() { model.Increase(); Refresh(); }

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
        view.SetPlayerCount(model.PlayerCount, model.CanDecrease, model.CanIncrease);
        view.SetPrivate(model.IsPrivate);
    }

    private static string DefaultRoomName()
    {
        string name = $"{PlayerProfile.Name}'s Room";
        return name.Length <= CreateRoomFormModel.MaxRoomNameLength ? name : "My Room";
    }
}
