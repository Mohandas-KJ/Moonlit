namespace Moonlit.Themes;

/// <summary>
/// Modular theme plugin contract registered with <see cref="ThemeManager"/>.
/// </summary>
public interface IClockThemeModule
{
    /// <summary>
    /// Metadata, capabilities, and optimized appearance options for this theme.
    /// </summary>
    ThemeMetadata Metadata { get; }

    /// <summary>
    /// Instantiates a fresh theme view instance for preview or live lock-screen rendering.
    /// </summary>
    IClockThemeView CreateView();
}
