namespace Moonlit.Themes;

/// <summary>
/// Supported appearance modes for lock-screen themes.
/// </summary>
public enum ThemeAppearanceMode
{
    /// <summary>
    /// Automatically adapts contrast and palette between dark and light based on backdrop luminance.
    /// </summary>
    Adaptive,

    /// <summary>
    /// Luminous typography tuned for dark atmospheric video backgrounds.
    /// </summary>
    Dark,

    /// <summary>
    /// Crisp high-contrast slate typography tuned for bright/light aesthetics.
    /// </summary>
    Light
}

/// <summary>
/// Describes an appearance option tailored for a specific theme module.
/// </summary>
public sealed record ThemeAppearanceOption(
    ThemeAppearanceMode Mode,
    string DisplayName,
    string Description
);
