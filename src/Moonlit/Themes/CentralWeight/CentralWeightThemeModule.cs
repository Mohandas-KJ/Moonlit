using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Animation;
using Moonlit.Themes.Default;

namespace Moonlit.Themes.CentralWeight;

/// <summary>
/// Registered Central Weight theme module entry.
/// Placeholder module queued for full visual implementation next.
/// </summary>
public sealed class CentralWeightThemeModule : IClockThemeModule
{
    public const string ThemeId = "central-weight";

    private static readonly IReadOnlyList<ThemeAppearanceOption> AppearanceOptions =
    [
        new(
            ThemeAppearanceMode.Adaptive,
            "Adaptive (Weight Balanced)",
            "Balances typographic weight dynamically against bright and dark video backdrops."
        ),
        new(
            ThemeAppearanceMode.Dark,
            "Dark (Deep Focus)",
            "Heavy centered dark-backdrop typography with subtle depth glow."
        ),
        new(
            ThemeAppearanceMode.Light,
            "Light (Daylight Weight)",
            "High-contrast ink weight tuned for bright ambient backdrops."
        )
    ];

    public ThemeMetadata Metadata { get; } = new(
        Id: ThemeId,
        Name: "Central Weight",
        Author: "Moonlit",
        Version: "0.1.0",
        Description: "Bold centered typographic clock lock screen theme (coming next).",
        IsImplemented: false,
        StatusBadge: "Coming Next",
        SupportsClockAlignment: false,
        Supports24HourFormat: true,
        SupportsSeconds: true,
        SupportsDimming: true,
        SupportedAppearances: AppearanceOptions
    );

    /// <summary>
    /// Safely falls back to the Default view until Central Weight's visual presenter is implemented.
    /// </summary>
    public IClockThemeView CreateView() => new CentralWeightPlaceholderView();

    private sealed class CentralWeightPlaceholderView : IClockThemeView
    {
        private readonly DefaultThemeView _fallback = new();

        public FrameworkElement VisualElement => _fallback.VisualElement;

        public void ApplyContext(ThemeRenderContext context) => _fallback.ApplyContext(context);

        public void AnimateClockOffset(double targetY, TimeSpan duration, EasingFunctionBase? easing = null) =>
            _fallback.AnimateClockOffset(targetY, duration, easing);

        public void ResetClockOffset() => _fallback.ResetClockOffset();

        public void AnimateHintOpacity(double targetOpacity, TimeSpan duration) =>
            _fallback.AnimateHintOpacity(targetOpacity, duration);

        public void UpdateTimeDisplay() => _fallback.UpdateTimeDisplay();
    }
}
