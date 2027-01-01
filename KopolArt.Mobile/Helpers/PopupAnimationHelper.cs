namespace KopolArt.Mobile.Helpers;

/// <summary>
/// GPU-composited animations for centered modal dialogs and bottom sheets (60 FPS on Android 8–17).
/// Cancels competing animations on rapid taps and guards touch input during exit.
/// </summary>
public static class PopupAnimationHelper
{
    private const string BackdropAnimName = "PopupBackdropAnim";
    private const string CardAnimName = "PopupCardAnim";
    private const double LightScrimOpacity = 0.55;
    private const double DarkScrimOpacity = 0.68;
    private const double DismissDragThreshold = 90;

    private static double GetTargetScrimOpacity() =>
        Application.Current?.RequestedTheme == AppTheme.Dark ? DarkScrimOpacity : LightScrimOpacity;

    private static void CancelAnimations(VisualElement backdrop, VisualElement card)
    {
        backdrop.AbortAnimation(BackdropAnimName);
        card.AbortAnimation(CardAnimName);
    }

    public static void ShowModal(View overlay, BoxView backdrop, View card)
    {
        CancelAnimations(backdrop, card);

        double targetScrim = GetTargetScrimOpacity();
        overlay.InputTransparent = false;
        overlay.Opacity = 1;
        overlay.IsVisible = true;

        backdrop.Opacity = 0;
        card.Opacity = 0;
        card.Scale = 0.92;
        card.TranslationY = 24;

        new Animation(v => backdrop.Opacity = v, 0, targetScrim, Easing.CubicOut)
            .Commit(backdrop, BackdropAnimName, length: 240);

        var cardAnim = new Animation
        {
            { 0, 1, new Animation(v => card.Opacity = v, 0, 1, Easing.CubicOut) },
            { 0, 1, new Animation(v => card.Scale = v, 0.92, 1.0, Easing.CubicOut) },
            { 0, 1, new Animation(v => card.TranslationY = v, 24, 0, Easing.CubicOut) }
        };
        cardAnim.Commit(card, CardAnimName, length: 260);
    }

    public static void HideModal(View overlay, BoxView backdrop, View card, Action? onClosed = null)
    {
        if (!overlay.IsVisible)
            return;

        CancelAnimations(backdrop, card);
        overlay.InputTransparent = true;

        double startScrim = backdrop.Opacity;
        double startOpacity = card.Opacity;
        double startScale = card.Scale;
        double startY = card.TranslationY;

        new Animation(v => backdrop.Opacity = v, startScrim, 0, Easing.CubicIn)
            .Commit(backdrop, BackdropAnimName, length: 180);

        var cardAnim = new Animation
        {
            { 0, 1, new Animation(v => card.Opacity = v, startOpacity, 0, Easing.CubicIn) },
            { 0, 1, new Animation(v => card.Scale = v, startScale, 0.94, Easing.CubicIn) },
            { 0, 1, new Animation(v => card.TranslationY = v, startY, 16, Easing.CubicIn) }
        };
        cardAnim.Commit(card, CardAnimName, length: 180, finished: (_, cancelled) =>
        {
            if (cancelled)
                return;

            overlay.IsVisible = false;
            overlay.InputTransparent = false;
            backdrop.Opacity = 0;
            card.Opacity = 1;
            card.Scale = 1;
            card.TranslationY = 0;
            onClosed?.Invoke();
        });
    }

    public static void ShowBottomSheet(View overlay, BoxView backdrop, View sheet)
    {
        CancelAnimations(backdrop, sheet);

        double targetScrim = GetTargetScrimOpacity();
        double startY = sheet.Height > 0 ? sheet.Height : 420;

        overlay.InputTransparent = false;
        overlay.Opacity = 1;
        overlay.IsVisible = true;

        backdrop.Opacity = 0;
        sheet.Opacity = 1;
        sheet.Scale = 1;
        sheet.TranslationY = startY;

        new Animation(v => backdrop.Opacity = v, 0, targetScrim, Easing.CubicOut)
            .Commit(backdrop, BackdropAnimName, length: 240);

        new Animation(v => sheet.TranslationY = v, startY, 0, Easing.CubicOut)
            .Commit(sheet, CardAnimName, length: 280);
    }

    public static void HideBottomSheet(View overlay, BoxView backdrop, View sheet, Action? onClosed = null)
    {
        if (!overlay.IsVisible)
            return;

        CancelAnimations(backdrop, sheet);
        overlay.InputTransparent = true;

        double startScrim = backdrop.Opacity;
        double startY = Math.Max(0, sheet.TranslationY);
        double endY = sheet.Height > 0 ? sheet.Height : 420;

        new Animation(v => backdrop.Opacity = v, startScrim, 0, Easing.CubicIn)
            .Commit(backdrop, BackdropAnimName, length: 200);

        new Animation(v => sheet.TranslationY = v, startY, endY, Easing.CubicIn)
            .Commit(sheet, CardAnimName, length: 200, finished: (_, cancelled) =>
            {
                if (cancelled)
                    return;

                overlay.IsVisible = false;
                overlay.InputTransparent = false;
                backdrop.Opacity = 0;
                sheet.TranslationY = 0;
                onClosed?.Invoke();
            });
    }

    public static void HandleBottomSheetPan(
        View overlay,
        BoxView backdrop,
        View sheet,
        PanUpdatedEventArgs e,
        Action? onClosed = null)
    {
        if (!overlay.IsVisible)
            return;

        double targetScrim = GetTargetScrimOpacity();
        double sheetHeight = sheet.Height > 0 ? sheet.Height : 420;

        switch (e.StatusType)
        {
            case GestureStatus.Started:
                CancelAnimations(backdrop, sheet);
                break;

            case GestureStatus.Running:
                double dy = Math.Max(0, e.TotalY);
                sheet.TranslationY = dy;
                double progress = Math.Clamp(dy / sheetHeight, 0, 1);
                backdrop.Opacity = targetScrim * (1.0 - progress);
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if (sheet.TranslationY > DismissDragThreshold)
                {
                    HideBottomSheet(overlay, backdrop, sheet, onClosed);
                }
                else
                {
                    double startY = sheet.TranslationY;
                    double startScrim = backdrop.Opacity;
                    new Animation(v => sheet.TranslationY = v, startY, 0, Easing.CubicOut)
                        .Commit(sheet, CardAnimName, length: 180);
                    new Animation(v => backdrop.Opacity = v, startScrim, targetScrim, Easing.CubicOut)
                        .Commit(backdrop, BackdropAnimName, length: 180);
                }
                break;
        }
    }

    public static void UpdateBottomSheetLayout(Border sheet, double width, double height)
    {
        if (height <= 0 || width <= 0)
            return;

        bool isLandscape = width > height;
        sheet.MaximumHeightRequest = isLandscape
            ? Math.Max(220, height - 20)
            : Math.Max(320, height * 0.88);

        if (width > 540)
        {
            sheet.HorizontalOptions = LayoutOptions.Center;
            sheet.WidthRequest = 480;
        }
        else
        {
            sheet.HorizontalOptions = LayoutOptions.Fill;
            sheet.WidthRequest = -1;
        }
    }
}
