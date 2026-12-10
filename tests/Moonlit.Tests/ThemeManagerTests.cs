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

    [Fact]
    public void BuiltInThemes_IncludeDefaultAndCentralWeight()
    {
        var manager = new ThemeManager();
        var themes = manager.GetAllThemes();

        Assert.Contains(themes, t => t.Metadata.Id == DefaultThemeModule.ThemeId && t.Metadata.Name == "Default" && t.Metadata.IsImplemented);
        Assert.Contains(themes, t => t.Metadata.Id == CentralWeightThemeModule.ThemeId && t.Metadata.Name == "Central Weight" && !t.Metadata.IsImplemented);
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
    public void ResolveRenderableTheme_FallsBackToImplementedTheme_WhenSelectedThemeIsNotImplemented()
    {
        var manager = new ThemeManager();

        var renderable = manager.ResolveRenderableTheme(CentralWeightThemeModule.ThemeId);

        Assert.Equal(DefaultThemeModule.ThemeId, renderable.Metadata.Id);
        Assert.True(renderable.Metadata.IsImplemented);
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
}
