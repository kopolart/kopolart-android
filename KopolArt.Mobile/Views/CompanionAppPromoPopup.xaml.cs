using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Views;

public partial class CompanionAppPromoPopup : ContentView
{
    private ICompanionAppService? _companionAppService;

    public CompanionAppPromoPopup()
    {
        InitializeComponent();
        SizeChanged += OnPopupSizeChanged;
    }

    private void OnPopupSizeChanged(object? sender, EventArgs e) =>
        PopupAnimationHelper.UpdateBottomSheetLayout(PromoCard, Width, Height);

    public void Show(ICompanionAppService companionAppService)
    {
        _companionAppService = companionAppService;
        ActionButton.Text = companionAppService.ActionButtonText;

        PopupAnimationHelper.ShowBottomSheet(this, BackdropScrim, PromoCard);
    }

    public void Hide() =>
        PopupAnimationHelper.HideBottomSheet(this, BackdropScrim, PromoCard);

    private void OnSheetPanUpdated(object? sender, PanUpdatedEventArgs e) =>
        PopupAnimationHelper.HandleBottomSheetPan(this, BackdropScrim, PromoCard, e);

    private async void OnPrimaryActionClicked(object? sender, EventArgs e)
    {
        var service = _companionAppService;
        Hide();
        if (service != null)
        {
            await service.OpenOrPromptInstallAsync();
        }
    }

    private void OnLaterClicked(object? sender, EventArgs e) => Hide();

    private void OnBackdropTapped(object? sender, TappedEventArgs e) => Hide();

    private async void OnDontShowAgainClicked(object? sender, EventArgs e)
    {
        var service = _companionAppService;
        Hide();
        if (service != null)
        {
            await service.SetStartupPromoEnabledAsync(false);
        }
    }
}
