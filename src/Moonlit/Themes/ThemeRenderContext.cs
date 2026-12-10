using Moonlit.Models;

namespace Moonlit.Themes;

/// <summary>
/// Immutable rendering state passed to an active <see cref="IClockThemeView"/>.
/// </summary>
public sealed record ThemeRenderContext(
    bool Use24HourFormat,
    bool ShowSeconds,
    string ClockAlignment,
    double DimmingOpacity,
    bool ShowDismissHint,
    ThemeAppearanceMode AppearanceMode,
    bool IsLightBackdropDetected = false
)
{
    /// <summary>
    /// Resolves whether the view should currently render in Light tone.
    /// </summary>
    public bool EffectiveIsLight => AppearanceMode switch
    {
        ThemeAppearanceMode.Light => true,
        ThemeAppearanceMode.Dark => false,
        ThemeAppearanceMode.Adaptive => IsLightBackdropDetected,
        _ => false
    };

    /// <summary>
    /// Builds a render context from persisted <see cref="AppSettings"/>.
    /// </summary>
    public static ThemeRenderContext FromSettings(
        AppSettings settings,
        bool showDismissHint,
        bool isLightBackdropDetected = false)
    {
        return new ThemeRenderContext(
            Use24HourFormat: settings.Use24HourFormat,
            ShowSeconds: settings.ShowSeconds,
            ClockAlignment: settings.ClockAlignment,
            DimmingOpacity: settings.DimmingOpacity,
            ShowDismissHint: showDismissHint,
            AppearanceMode: ParseAppearanceMode(settings.ThemeAppearanceMode),
            IsLightBackdropDetected: isLightBackdropDetected
        );
    }

    public static ThemeAppearanceMode ParseAppearanceMode(string? value)
    {
        if (Enum.TryParse<ThemeAppearanceMode>(value, ignoreCase: true, out var parsed))
        {
            return parsed;
        }
        return ThemeAppearanceMode.Adaptive;
    }
}
