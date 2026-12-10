using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace Moonlit.Themes;

/// <summary>
/// Contract implemented by theme visual presenters hosted in previews and on the lock screen.
/// </summary>
public interface IClockThemeView
{
    /// <summary>
    /// Root WPF element hosted inside a ContentControl or layout container.
    /// </summary>
    FrameworkElement VisualElement { get; }

    /// <summary>
    /// Applies updated clock, dimming, alignment, and appearance tone settings.
    /// </summary>
    void ApplyContext(ThemeRenderContext context);

    /// <summary>
    /// Smoothly animates the clock container's vertical offset (used during PIN entry reveal).
    /// </summary>
    void AnimateClockOffset(double targetY, TimeSpan duration, EasingFunctionBase? easing = null);

    /// <summary>
    /// Immediately resets the clock offset back to its resting position.
    /// </summary>
    void ResetClockOffset();

    /// <summary>
    /// Smoothly animates the dismiss/sign-in hint opacity.
    /// </summary>
    void AnimateHintOpacity(double targetOpacity, TimeSpan duration);

    /// <summary>
    /// Forces an immediate clock time/date text refresh.
    /// </summary>
    void UpdateTimeDisplay();
}
