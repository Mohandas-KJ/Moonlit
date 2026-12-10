using System;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Themes.CentralWeight;
using Moonlit.Themes.Default;

namespace Moonlit.Themes;

/// <summary>
/// Central registry and factory managing Moonlit lock-screen theme modules.
/// </summary>
public sealed class ThemeManager
{
    private readonly List<IClockThemeModule> _themes = [];
    private readonly Dictionary<string, IClockThemeModule> _themesById = new(StringComparer.OrdinalIgnoreCase);

    public ThemeManager()
    {
        RegisterBuiltInThemes();
    }

    private void RegisterBuiltInThemes()
    {
        RegisterTheme(new DefaultThemeModule());
        RegisterTheme(new CentralWeightThemeModule());
    }

    /// <summary>
    /// Registers or replaces a theme module by its unique <see cref="ThemeMetadata.Id"/>.
    /// </summary>
    public void RegisterTheme(IClockThemeModule module)
    {
        ArgumentNullException.ThrowIfNull(module);

        var id = module.Metadata.Id;
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Theme metadata Id cannot be empty.", nameof(module));

        if (_themesById.TryGetValue(id, out var existing))
        {
            var index = _themes.IndexOf(existing);
            if (index >= 0)
            {
                _themes[index] = module;
            }
        }
        else
        {
            _themes.Add(module);
        }

        _themesById[id] = module;
    }

    /// <summary>
    /// Returns all registered theme modules in display order.
    /// </summary>
    public IReadOnlyList<IClockThemeModule> GetAllThemes() => _themes.AsReadOnly();

    /// <summary>
    /// Finds a theme module by id, or falls back to the Default theme.
    /// </summary>
    public IClockThemeModule GetThemeOrDefault(string? themeId)
    {
        if (!string.IsNullOrWhiteSpace(themeId) && _themesById.TryGetValue(themeId.Trim(), out var match))
        {
            return match;
        }

        return _themesById[DefaultThemeModule.ThemeId];
    }

    /// <summary>
    /// Resolves a theme suitable for live rendering (falls back to Default if the selected module is not yet implemented).
    /// </summary>
    public IClockThemeModule ResolveRenderableTheme(string? themeId)
    {
        var candidate = GetThemeOrDefault(themeId);
        if (candidate.Metadata.IsImplemented)
        {
            return candidate;
        }

        return _themes.FirstOrDefault(t => t.Metadata.IsImplemented)
            ?? _themesById[DefaultThemeModule.ThemeId];
    }
}
