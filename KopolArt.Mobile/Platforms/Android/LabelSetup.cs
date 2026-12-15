#if ANDROID
using Android.Text;
using Android.Util;
using Android.Widget;
using KopolArt.Mobile.Helpers;
using Microsoft.Maui.Handlers;

namespace KopolArt.Mobile.Platforms.Android;

public static class LabelSetup
{
    private const float IconSafeHorizontalPaddingDp = 2.5f;

    public static void ConfigureLabel()
    {
        TypefaceCache.Initialize();

        // Mapper keys must be real property names: the chained action runs after that
        // property's own mapping (and once at handler creation), never for invented keys.
        static void PreserveLabelFont(Microsoft.Maui.Handlers.ILabelHandler handler, Microsoft.Maui.ILabel view)
        {
            if (view is Microsoft.Maui.Controls.Label label && handler.PlatformView is TextView textView)
            {
                TypefaceCache.ApplyTypeface(textView, label.FontFamily, label.FontAttributes);
                TypefaceCache.AttachFontPreserver(textView, () => label.FontFamily, () => label.FontAttributes);
                ConfigureIconTextView(textView, label);
            }
        }

        static void PreserveIconMetrics(Microsoft.Maui.Handlers.ILabelHandler handler, Microsoft.Maui.ILabel view)
        {
            if (view is Microsoft.Maui.Controls.Label label && handler.PlatformView is TextView textView)
            {
                ConfigureIconTextView(textView, label);
            }
        }

        LabelHandler.Mapper.AppendToMapping(nameof(Label.FontFamily), PreserveLabelFont);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.FontAttributes), PreserveLabelFont);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.Padding), PreserveIconMetrics);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.FontSize), PreserveIconMetrics);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.FontAutoScalingEnabled), PreserveIconMetrics);

        LabelHandler.Mapper.AppendToMapping("JustifyText", (handler, view) =>
        {
            if (view is Microsoft.Maui.Controls.Label label && handler.PlatformView is TextView textView)
            {
                if (global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.O)
                {
                    textView.JustificationMode = LabelHelper.GetJustifyText(label)
                        ? JustificationMode.InterWord
                        : JustificationMode.None;
                }
            }
        });

        static void PreserveButtonFont(Microsoft.Maui.Handlers.IButtonHandler handler, Microsoft.Maui.IButton view)
        {
            if (view is Microsoft.Maui.Controls.Button button && handler.PlatformView is TextView textView)
            {
                TypefaceCache.ApplyTypeface(textView, button.FontFamily, button.FontAttributes);
                TypefaceCache.AttachFontPreserver(textView, () => button.FontFamily, () => button.FontAttributes);
            }
        }

        ButtonHandler.Mapper.AppendToMapping(nameof(Microsoft.Maui.Controls.Button.FontFamily), PreserveButtonFont);
        ButtonHandler.Mapper.AppendToMapping(nameof(Microsoft.Maui.Controls.Button.FontAttributes), PreserveButtonFont);

        static void PreserveEntryFont(Microsoft.Maui.Handlers.IEntryHandler handler, Microsoft.Maui.IEntry view)
        {
            if (view is Microsoft.Maui.Controls.Entry entry && handler.PlatformView is TextView textView)
            {
                TypefaceCache.ApplyTypeface(textView, entry.FontFamily, entry.FontAttributes);
                TypefaceCache.AttachFontPreserver(textView, () => entry.FontFamily, () => entry.FontAttributes);
            }
        }

        static void RemoveEntryUnderline(Microsoft.Maui.Handlers.IEntryHandler handler, Microsoft.Maui.IEntry view)
        {
            if (view is Microsoft.Maui.Controls.Entry entry && handler.PlatformView is global::Android.Widget.EditText editText)
            {
                bool hasExplicitBackground =
                    (entry.BackgroundColor != null && !entry.BackgroundColor.Equals(Colors.Transparent)) ||
                    (entry.Background is SolidColorBrush brush && brush.Color != null && !brush.Color.Equals(Colors.Transparent)) ||
                    (entry.Background != null && entry.Background is not SolidColorBrush);

                if (!hasExplicitBackground)
                {
                    editText.Background = null;
                    editText.BackgroundTintList = global::Android.Content.Res.ColorStateList.ValueOf(global::Android.Graphics.Color.Transparent);
                    editText.SetPadding(editText.PaddingLeft, 0, editText.PaddingRight, 0);
                }
            }
        }

        EntryHandler.Mapper.AppendToMapping(nameof(Entry.FontFamily), PreserveEntryFont);
        EntryHandler.Mapper.AppendToMapping(nameof(Entry.FontAttributes), PreserveEntryFont);
        EntryHandler.Mapper.AppendToMapping(nameof(Entry.Background), RemoveEntryUnderline);
        EntryHandler.Mapper.AppendToMapping(nameof(Entry.BackgroundColor), RemoveEntryUnderline);

        static void PreserveEditorFont(Microsoft.Maui.Handlers.IEditorHandler handler, Microsoft.Maui.IEditor view)
        {
            if (view is Microsoft.Maui.Controls.Editor editor && handler.PlatformView is TextView textView)
            {
                TypefaceCache.ApplyTypeface(textView, editor.FontFamily, editor.FontAttributes);
                TypefaceCache.AttachFontPreserver(textView, () => editor.FontFamily, () => editor.FontAttributes);
            }
        }

        EditorHandler.Mapper.AppendToMapping(nameof(Editor.FontFamily), PreserveEditorFont);
        EditorHandler.Mapper.AppendToMapping(nameof(Editor.FontAttributes), PreserveEditorFont);
    }

    /// <summary>
    /// Prevents right-edge glyph clipping on older Android devices / fractional-DPI screens
    /// by ensuring icon font TextViews have symmetric horizontal breathing room and use DIP
    /// sizing (unaffected by system text scaling).
    /// </summary>
    private static void ConfigureIconTextView(TextView textView, Label label)
    {
        if (!TypefaceCache.IsIconFont(label.FontFamily)) return;

        var metrics = textView.Resources?.DisplayMetrics ?? textView.Context?.Resources?.DisplayMetrics;
        if (metrics == null) return;

        if (label.FontSize > 0)
        {
            float targetPx = TypedValue.ApplyDimension(ComplexUnitType.Dip, (float)label.FontSize, metrics);
            if (Math.Abs(textView.TextSize - targetPx) > 0.5f)
            {
                textView.SetTextSize(ComplexUnitType.Dip, (float)label.FontSize);
            }
        }

        int minHorizontalPx = (int)Math.Ceiling(
            TypedValue.ApplyDimension(ComplexUnitType.Dip, IconSafeHorizontalPaddingDp, metrics));
        int newLeft = Math.Max(textView.PaddingLeft, minHorizontalPx);
        int newRight = Math.Max(textView.PaddingRight, minHorizontalPx);

        if (newLeft != textView.PaddingLeft || newRight != textView.PaddingRight)
        {
            textView.SetPadding(newLeft, textView.PaddingTop, newRight, textView.PaddingBottom);
        }
    }
}
#endif