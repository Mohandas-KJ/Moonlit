using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace Moonlit.Themes.CentralWeight;

/// <summary>
/// Theme view adapter hosting <see cref="CentralWeightOverlay"/>.
/// Clock alignment is intentionally ignored because Central Weight locks the clock at top-center.
/// </summary>
public sealed class CentralWeightThemeView : IClockThemeView
{
    private readonly CentralWeightOverlay _overlay;

    public CentralWeightThemeView()
    {
        _overlay = new CentralWeightOverlay();
    }

    public FrameworkElement VisualElement => _overlay;

    public void ApplyContext(ThemeRenderContext context)
    {
        _overlay.Use24HourFormat = context.Use24HourFormat;
        _overlay.DimmingOpacity = context.DimmingOpacity;
        _overlay.ShowDismissHint = context.ShowDismissHint;
        _overlay.ApplyAppearanceTone(context.EffectiveIsLight);
    }

    public void AnimateClockOffset(double targetY, TimeSpan duration, EasingFunctionBase? easing = null)
    {
        _overlay.AnimateClockOffset(targetY, duration, easing);
    }

    public void ResetClockOffset()
    {
        _overlay.ResetClockOffset();
    }

    public void AnimateHintOpacity(double targetOpacity, TimeSpan duration)
    {
        _overlay.AnimateHintOpacity(targetOpacity, duration);
    }

    public void UpdateTimeDisplay()
    {
        _overlay.UpdateTimeDisplay();
    }
}
