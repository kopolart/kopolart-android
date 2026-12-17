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

    private void OnPopupSizeChanged(object? sender, EventArgs e)
    {
        if (Height > 0)
        {
            bool isLandscape = Width > Height;
            PromoCard.MaximumHeightRequest = isLandscape
                ? Math.Max(220, Height - 32)
                : Math.Min(500, Height - 48);
        }
    }

    public void Show(ICompanionAppService companionAppService)
    {
        _companionAppService = companionAppService;
        ActionButton.Text = companionAppService.ActionButtonText;

        IsVisible = true;
        Opacity = 0;
        var showAnim = new Animation(v => Opacity = v, 0, 1, Easing.CubicOut);
        showAnim.Commit(this, "CompanionFadeIn", length: 320);
    }

    public void Hide()
    {
        if (!IsVisible)
            return;

        var hideAnim = new Animation(v => Opacity = v, 1, 0, Easing.CubicIn);
        hideAnim.Commit(this, "CompanionFadeOut", length: 220, finished: (_, _) =>
        {
            IsVisible = false;
        });
    }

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
