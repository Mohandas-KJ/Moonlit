using System;
using System.Windows;
using System.Windows.Media.Animation;
using Moonlit.Views;

namespace Moonlit.Themes.Default;

/// <summary>
/// Theme view adapter wrapping the classic Moonlit <see cref="ClockOverlay"/> design.
/// Preserves the exact visual design and animations while integrating into <see cref="ThemeManager"/>.
/// </summary>
public sealed class DefaultThemeView : IClockThemeView
{
    private readonly ClockOverlay _overlay;

    public DefaultThemeView()
    {
        _overlay = new ClockOverlay();
    }

    public FrameworkElement VisualElement => _overlay;

    public void ApplyContext(ThemeRenderContext context)
    {
        _overlay.Use24HourFormat = context.Use24HourFormat;
        _overlay.ShowSeconds = context.ShowSeconds;
        _overlay.ClockAlignment = context.ClockAlignment;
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
