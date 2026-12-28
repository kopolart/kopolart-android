namespace KopolArt.Mobile.Services;

public interface ICompanionAppService
{
    bool IsCompanionInstalled { get; }
    string ActionButtonText { get; }
    string CardSubtitle { get; }
    bool IsStartupPromoEnabled { get; }

    bool IsWallArtInstalled { get; }
    string WallArtActionButtonText { get; }
    string WallArtSubtitle { get; }

    Task OpenOrPromptInstallAsync();
    Task OpenWallArtOrPromptInstallAsync();
    Task<bool> ShouldShowStartupPromoAsync();
    Task MarkPromoShownAsync();
    Task SetStartupPromoEnabledAsync(bool enabled);
    void MarkStartupSessionHandled();
}
