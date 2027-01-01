using KopolArt.Mobile.Helpers;

namespace KopolArt.Mobile.Views;

public partial class SocialPromoPopup : ContentView
{
    public SocialPromoPopup()
    {
        InitializeComponent();
        SizeChanged += OnPopupSizeChanged;
    }

    private void OnPopupSizeChanged(object? sender, EventArgs e) =>
        PopupAnimationHelper.UpdateBottomSheetLayout(PromoCard, Width, Height);

    public void Show() =>
        PopupAnimationHelper.ShowBottomSheet(this, BackdropScrim, PromoCard);

    public event EventHandler? Closed;

    public void Hide() =>
        PopupAnimationHelper.HideBottomSheet(this, BackdropScrim, PromoCard, () => Closed?.Invoke(this, EventArgs.Empty));

    private void OnSheetPanUpdated(object? sender, PanUpdatedEventArgs e) =>
        PopupAnimationHelper.HandleBottomSheetPan(this, BackdropScrim, PromoCard, e, () => Closed?.Invoke(this, EventArgs.Empty));

    private void OnCloseTapped(object? sender, TappedEventArgs e) => Hide();

    private void OnBackdropTapped(object? sender, TappedEventArgs e) => Hide();

    /// <summary>
    /// Opens a social link in its native app, falling back to the browser.
    /// Shared by all social button handlers.
    /// </summary>
    private static async Task OpenSocialAsync(string url)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(url));
        }
        catch
        {
            // Fallback: open in browser
            try
            {
                await Browser.OpenAsync(url, BrowserLaunchMode.SystemPreferred);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to open social url '{url}': {ex.Message}");
            }
        }
    }

    private async void OnInstagramTapped(object? sender, TappedEventArgs e)
        => await OpenSocialAsync(Constants.Urls.Instagram);

    private async void OnTelegramTapped(object? sender, TappedEventArgs e)
        => await OpenSocialAsync(Constants.Urls.Telegram);

    private async void OnEitaTapped(object? sender, TappedEventArgs e)
        => await OpenSocialAsync(Constants.Urls.Eita);

    private async void OnBaleTapped(object? sender, TappedEventArgs e)
        => await OpenSocialAsync(Constants.Urls.Bale);
}
