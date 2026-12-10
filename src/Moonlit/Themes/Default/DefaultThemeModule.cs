using System.Collections.Generic;

namespace Moonlit.Themes.Default;

/// <summary>
/// Built-in Default lock-screen theme module presenting the classic atmospheric Moonlit clock and date display.
/// </summary>
public sealed class DefaultThemeModule : IClockThemeModule
{
    public const string ThemeId = "default";

    private static readonly IReadOnlyList<ThemeAppearanceOption> AppearanceOptions =
    [
        new(
            ThemeAppearanceMode.Adaptive,
            "Adaptive (Auto Dark / Light)",
            "Automatically adjusts clock contrast between Dark and Light tones based on video brightness."
        ),
        new(
            ThemeAppearanceMode.Dark,
            "Dark (Classic Atmospheric)",
            "Crisp luminous white typography with subtle dark vignette — optimal for atmospheric videos."
        ),
        new(
            ThemeAppearanceMode.Light,
            "Light (Bright Frosted)",
            "High-contrast slate typography with soft luminous scrim for bright scenes."
        )
    ];

    public ThemeMetadata Metadata { get; } = new(
        Id: ThemeId,
        Name: "Default",
        Author: "Moonlit",
        Version: "1.0.0",
        Description: "Classic atmospheric clock and date overlay with customizable alignment, dimming, and adaptive contrast.",
        IsImplemented: true,
        StatusBadge: "Available",
        SupportsClockAlignment: true,
        Supports24HourFormat: true,
        SupportsSeconds: true,
        SupportsDimming: true,
        SupportedAppearances: AppearanceOptions
    );

    public IClockThemeView CreateView() => new DefaultThemeView();
}
