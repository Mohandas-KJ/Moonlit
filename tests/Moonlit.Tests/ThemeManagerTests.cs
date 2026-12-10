using System;
using System.Windows;
using System.Windows.Media.Animation;
using Moonlit.Models;
using Moonlit.Themes;
using Moonlit.Themes.CentralWeight;
using Moonlit.Themes.Default;

namespace Moonlit.Tests;

public class ThemeManagerTests
{
    private sealed class CustomTestThemeModule : IClockThemeModule
    {
        public ThemeMetadata Metadata { get; } = new(
            Id: "custom-test",
            Name: "Custom Test",
            Author: "Tester",
            Version: "1.0.0",
            Description: "Test custom theme module.",
            IsImplemented: true,
            StatusBadge: "Available",
            SupportsClockAlignment: true,
            Supports24HourFormat: true,
            SupportsSeconds: false,
            SupportsDimming: true,
            SupportedAppearances:
            [
                new(ThemeAppearanceMode.Adaptive, "Adaptive", "Auto contrast"),
                new(ThemeAppearanceMode.Dark, "Dark", "Dark mode")
            ]
        );

        public IClockThemeView CreateView() => throw new NotSupportedException("View creation requires STA UI thread.");
    }

    private sealed class UnimplementedTestThemeModule : IClockThemeModule
    {
        public ThemeMetadata Metadata { get; } = new(
            Id: "future-theme",
            Name: "Future Theme",
            Author: "Tester",
            Version: "0.1.0",
            Description: "Unimplemented theme.",
            IsImplemented: false,
            StatusBadge: "Coming Soon",
            SupportsClockAlignment: false,
            Supports24HourFormat: true,
            SupportsSeconds: false,
            SupportsDimming: true,
            SupportedAppearances:
            [
                new(ThemeAppearanceMode.Adaptive, "Adaptive", "Auto contrast")
            ]
        );

        public IClockThemeView CreateView() => throw new NotSupportedException();
    }

    [Fact]
    public void BuiltInThemes_IncludeDefaultAndCentralWeight_WithExpectedAlignmentRules()
    {
        var manager = new ThemeManager();
        var themes = manager.GetAllThemes();

        var defaultTheme = Assert.Single(themes, t => t.Metadata.Id == DefaultThemeModule.ThemeId);
        var centralWeightTheme = Assert.Single(themes, t => t.Metadata.Id == CentralWeightThemeModule.ThemeId);

        Assert.Equal("Default", defaultTheme.Metadata.Name);
        Assert.True(defaultTheme.Metadata.IsImplemented);
        Assert.True(defaultTheme.Metadata.SupportsClockAlignment);

        Assert.Equal("Central Weight", centralWeightTheme.Metadata.Name);
        Assert.True(centralWeightTheme.Metadata.IsImplemented);
        Assert.False(centralWeightTheme.Metadata.SupportsClockAlignment);
    }

    [Fact]
    public void GetThemeOrDefault_ResolvesCaseInsensitively_AndFallsBackToDefault()
    {
        var manager = new ThemeManager();

        var resolvedDefault = manager.GetThemeOrDefault("DEFAULT");
        var resolvedCentral = manager.GetThemeOrDefault("central-weight");
        var resolvedUnknown = manager.GetThemeOrDefault("non-existent-theme");

        Assert.Equal(DefaultThemeModule.ThemeId, resolvedDefault.Metadata.Id);
        Assert.Equal(CentralWeightThemeModule.ThemeId, resolvedCentral.Metadata.Id);
        Assert.Equal(DefaultThemeModule.ThemeId, resolvedUnknown.Metadata.Id);
    }

    [Fact]
    public void ResolveRenderableTheme_ResolvesImplementedThemes_AndFallsBackWhenUnimplemented()
    {
        var manager = new ThemeManager();
        manager.RegisterTheme(new UnimplementedTestThemeModule());

        var centralWeight = manager.ResolveRenderableTheme(CentralWeightThemeModule.ThemeId);
        var fallback = manager.ResolveRenderableTheme("future-theme");

        Assert.Equal(CentralWeightThemeModule.ThemeId, centralWeight.Metadata.Id);
        Assert.True(centralWeight.Metadata.IsImplemented);
        Assert.Equal(DefaultThemeModule.ThemeId, fallback.Metadata.Id);
        Assert.True(fallback.Metadata.IsImplemented);
    }

    [Fact]
    public void RegisterTheme_AllowsFlexibleModuleExtensionAndReplacement()
    {
        var manager = new ThemeManager();
        var customModule = new CustomTestThemeModule();

        manager.RegisterTheme(customModule);

        var resolved = manager.GetThemeOrDefault("custom-test");
        Assert.Same(customModule, resolved);
        Assert.Equal(3, manager.GetAllThemes().Count);
    }

    [Theory]
    [InlineData("Adaptive", false, false)]
    [InlineData("Adaptive", true, true)]
    [InlineData("Dark", true, false)]
    [InlineData("Light", false, true)]
    [InlineData("invalid", false, false)]
    public void ThemeRenderContext_ResolvesEffectiveIsLightCorrectly(
        string modeText,
        bool lightBackdropDetected,
        bool expectedEffectiveIsLight)
    {
        var settings = new AppSettings
        {
            ThemeAppearanceMode = modeText
        };

        var context = ThemeRenderContext.FromSettings(settings, showDismissHint: true, isLightBackdropDetected: lightBackdropDetected);

        Assert.Equal(expectedEffectiveIsLight, context.EffectiveIsLight);
    }

    [Theory]
    [InlineData(2026, 9, 25, 8, 39, false, "8", "39")]
    [InlineData(2026, 12, 10, 19, 59, false, "7", "59")]
    [InlineData(2026, 12, 10, 0, 5, false, "12", "05")]
    [InlineData(2026, 12, 10, 19, 59, true, "19", "59")]
    [InlineData(2026, 12, 10, 8, 5, true, "08", "05")]
    public void CentralWeightOverlay_FormatDisplayValues_Formats12And24HourWithoutError(
        int year, int month, int day, int hour, int minute, bool use24Hour,
        string expectedHour, string expectedMinute)
    {
        var timestamp = new DateTime(year, month, day, hour, minute, 0);

        var (dateText, hourText, minuteText) = CentralWeightOverlay.FormatDisplayValues(timestamp, use24Hour);

        Assert.Equal(timestamp.ToString("dddd, MMMM d"), dateText);
        Assert.Equal(expectedHour, hourText);
        Assert.Equal(expectedMinute, minuteText);
    }
}
