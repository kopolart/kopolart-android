namespace KopolArt.Mobile.Models;

/// <summary>
/// Immutable metadata for a store distribution channel (Cafe Bazaar or Myket).
/// </summary>
public sealed class StoreProfile
{
    public required string ChannelName { get; init; }
    public required string StoreDisplayName { get; init; }
    public required string StorePackageName { get; init; }
    public required string DetailsDeepLinkFormat { get; init; }
    public required string ReviewDeepLinkFormat { get; init; }
    public required bool ReviewUsesEditAction { get; init; }
    public required string WebFallbackUrlFormat { get; init; }
    public required string UpdateButtonText { get; init; }
    public required string RateButtonText { get; init; }
    public required string RateCardSubtitle { get; init; }
    public required string RateDialogTitle { get; init; }
    public required string RateDialogMessage { get; init; }
    public required string StoreUnavailableTitle { get; init; }
    public required string StoreUnavailableMessage { get; init; }

    public static StoreProfile Bazaar { get; } = new()
    {
        ChannelName = "Bazaar",
        StoreDisplayName = "بازار",
        StorePackageName = "com.farsitel.bazaar",
        DetailsDeepLinkFormat = "bazaar://details?id={0}",
        ReviewDeepLinkFormat = "bazaar://details?id={0}",
        ReviewUsesEditAction = true,
        WebFallbackUrlFormat = "https://cafebazaar.ir/app/{0}",
        UpdateButtonText = "به‌روزرسانی از بازار",
        RateButtonText = "ثبت امتیاز در بازار",
        RateCardSubtitle = "با ثبت امتیاز ۵ ستاره در بازار، از توسعه رایگان کپل‌آرت حمایت کنید.",
        RateDialogTitle = "امتیازدهی به کپل‌آرت در بازار",
        RateDialogMessage = "اگر از اپلیکیشن کپل‌آرت راضی هستید، با ثبت امتیاز و نظر خود در بازار به ما انگیزه و به دیده شدن برنامه کمک می‌کنید. آیا مایلید اکنون صفحه کپل‌آرت در بازار باز شود؟",
        StoreUnavailableTitle = "بازار در دسترس نیست",
        StoreUnavailableMessage = "برای دریافت نسخه جدید، کپل‌آرت را از بازار به‌روزرسانی کنید."
    };

    public static StoreProfile Myket { get; } = new()
    {
        ChannelName = "Myket",
        StoreDisplayName = "مایکت",
        StorePackageName = "ir.mservices.market",
        DetailsDeepLinkFormat = "myket://details?id={0}",
        ReviewDeepLinkFormat = "myket://comment?id={0}",
        ReviewUsesEditAction = false,
        WebFallbackUrlFormat = "https://myket.ir/app/{0}",
        UpdateButtonText = "به‌روزرسانی از مایکت",
        RateButtonText = "ثبت امتیاز در مایکت",
        RateCardSubtitle = "با ثبت امتیاز ۵ ستاره در مایکت، از توسعه رایگان کپل‌آرت حمایت کنید.",
        RateDialogTitle = "امتیازدهی به کپل‌آرت در مایکت",
        RateDialogMessage = "اگر از اپلیکیشن کپل‌آرت راضی هستید، با ثبت امتیاز و نظر خود در مایکت به ما انگیزه و به دیده شدن برنامه کمک می‌کنید. آیا مایلید اکنون صفحه کپل‌آرت در مایکت باز شود؟",
        StoreUnavailableTitle = "مایکت در دسترس نیست",
        StoreUnavailableMessage = "برای دریافت نسخه جدید، کپل‌آرت را از مایکت به‌روزرسانی کنید."
    };

    public static StoreProfile? Current
    {
        get
        {
#if BAZAAR_BUILD
            return Bazaar;
#elif MYKET_BUILD
            return Myket;
#else
            return null;
#endif
        }
    }
}
