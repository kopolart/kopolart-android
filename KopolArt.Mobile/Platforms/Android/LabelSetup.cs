#if ANDROID
using Android.Text;
using Android.Util;
using Android.Widget;
using KopolArt.Mobile.Helpers;
using Microsoft.Maui.Handlers;

namespace KopolArt.Mobile.Platforms.Android;

public static class LabelSetup
{
    private const float IconSafeSideMarginDp = 1.5f;
    private const float IconMinSafeSideMarginPx = 2.0f;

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
        LabelHandler.Mapper.AppendToMapping(nameof(Label.Text), PreserveIconMetrics);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.Padding), PreserveIconMetrics);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.FontSize), PreserveIconMetrics);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.FontAutoScalingEnabled), PreserveIconMetrics);
        LabelHandler.Mapper.AppendToMapping(nameof(Label.HorizontalTextAlignment), PreserveIconMetrics);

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
    /// Prevents right-edge glyph clipping on older Android devices / low-DPI screens
    /// by expanding MinWidth (not Padding, which Android TextView.onDraw subtracts from clipRect)
    /// using actual glyph bounds and overhang while centering single-glyph icon labels.
    /// </summary>
    private static void ConfigureIconTextView(TextView textView, Label label)
    {
        if (!TypefaceCache.IsIconFont(label.FontFamily)) return;

        var metrics = textView.Resources?.DisplayMetrics ?? textView.Context?.Resources?.DisplayMetrics;
        if (metrics == null) return;

        TypefaceCache.ApplyTypeface(textView, label.FontFamily, label.FontAttributes);

        if (label.FontSize > 0)
        {
            float targetPx = TypedValue.ApplyDimension(ComplexUnitType.Dip, (float)label.FontSize, metrics);
            if (Math.Abs(textView.TextSize - targetPx) > 0.5f)
            {
                textView.SetTextSize(ComplexUnitType.Dip, (float)label.FontSize);
            }
        }

        var glyphText = !string.IsNullOrEmpty(label.Text) ? label.Text : (textView.Text ?? string.Empty);
        var paint = textView.Paint;
        float advanceWidth = 0f;
        float visualWidth = 0f;
        float leftOverhang = 0f;
        float rightOverhang = 0f;

        if (paint != null && glyphText.Length > 0)
        {
            advanceWidth = paint.MeasureText(glyphText);
            using var bounds = new global::Android.Graphics.Rect();
            paint.GetTextBounds(glyphText, 0, glyphText.Length, bounds);
            if (!bounds.IsEmpty)
            {
                visualWidth = bounds.Width();
                leftOverhang = Math.Max(0f, -bounds.Left);
                rightOverhang = Math.Max(0f, bounds.Right - advanceWidth);
            }
        }

        float baseWidthPx = Math.Max(advanceWidth, visualWidth);
        float safeSidePx = Math.Max(
            IconMinSafeSideMarginPx,
            TypedValue.ApplyDimension(ComplexUnitType.Dip, IconSafeSideMarginDp, metrics));
        float requiredContentPx = baseWidthPx + leftOverhang + rightOverhang + (safeSidePx * 2f);
        int desiredMinWidth = (int)Math.Ceiling(requiredContentPx) + textView.CompoundPaddingLeft + textView.CompoundPaddingRight;

        // Android TextView.TextAlignment (set to ViewStart by MAUI in RTL) overrides Gravity!
        // Both TextAlignment.Center and GravityFlags.CenterHorizontal must be set so the glyph
        // stays truly centered inside the widened clip rect instead of pinning to the right edge.
        if (label.HorizontalTextAlignment != Microsoft.Maui.TextAlignment.End && glyphText.Length <= 2)
        {
            if (textView.TextAlignment != global::Android.Views.TextAlignment.Center)
            {
                textView.TextAlignment = global::Android.Views.TextAlignment.Center;
            }

            var verticalGravity = textView.Gravity & global::Android.Views.GravityFlags.VerticalGravityMask;
            var centeredGravity = verticalGravity | global::Android.Views.GravityFlags.CenterHorizontal;
            if (textView.Gravity != centeredGravity)
            {
                textView.Gravity = centeredGravity;
            }
        }

        if (textView.MinWidth != desiredMinWidth || textView.MinimumWidth != desiredMinWidth)
        {
            textView.SetMinWidth(desiredMinWidth);
            textView.SetMinimumWidth(desiredMinWidth);
            textView.RequestLayout();
        }
    }
}
#endif