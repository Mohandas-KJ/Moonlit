using System.Collections.Generic;

namespace Moonlit.Themes.CentralWeight;

/// <summary>
/// Built-in Central Weight theme module featuring fixed top-center bold rounded typography.
/// Clock position changes are intentionally disabled by design (<see cref="ThemeMetadata.SupportsClockAlignment"/> = false).
/// </summary>
public sealed class CentralWeightThemeModule : IClockThemeModule
{
    public const string ThemeId = "central-weight";

    private static readonly IReadOnlyList<ThemeAppearanceOption> AppearanceOptions =
    [
        new(
            ThemeAppearanceMode.Adaptive,
            "Adaptive (Weight Balanced)",
            "Balances bold top-center typography dynamically against dark and light video backdrops."
        ),
        new(
            ThemeAppearanceMode.Dark,
            "Dark (Crisp White)",
            "Luminous bold rounded white numerals and clean date text over atmospheric scenes."
        ),
        new(
            ThemeAppearanceMode.Light,
            "Light (Daylight Ink)",
            "High-contrast slate rounded numerals with a soft luminous scrim for bright scenes."
        )
    ];

    public ThemeMetadata Metadata { get; } = new(
        Id: ThemeId,
        Name: "Central Weight",
        Author: "Moonlit",
        Version: "1.0.0",
        Description: "Fixed top-center bold rounded typography inspired by classic scenic lock screens.",
        IsImplemented: true,
        StatusBadge: "Available",
        SupportsClockAlignment: false,
        Supports24HourFormat: true,
        SupportsSeconds: false,
        SupportsDimming: true,
        SupportedAppearances: AppearanceOptions
    );

    public IClockThemeView CreateView() => new CentralWeightThemeView();
}
