namespace KopolArt.Mobile.Services;

public interface IStoreRatingService
{
    bool SupportsStoreRating { get; }
    string StoreDisplayName { get; }
    string RateButtonText { get; }
    string RateCardSubtitle { get; }

    /// <summary>
    /// Shows a customized Persian confirmation alert first, and opens the active store's
    /// rating/review page only if the user confirms.
    /// </summary>
    Task ShowRatingDialogAndOpenStoreAsync();

    /// <summary>
    /// Gently prompts the user once after 3+ launches and 15+ minutes of usage (store builds only).
    /// Returns true if the rating dialog was shown during this call.
    /// </summary>
    Task<bool> TryPromptIfEligibleAsync();
}
