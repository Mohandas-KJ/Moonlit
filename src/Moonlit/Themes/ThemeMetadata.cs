using System.Collections.Generic;

namespace Moonlit.Themes;

/// <summary>
/// Declarative metadata and capability flags for a Moonlit lock-screen theme module.
/// </summary>
public sealed record ThemeMetadata(
    string Id,
    string Name,
    string Author,
    string Version,
    string Description,
    bool IsImplemented,
    string StatusBadge,
    bool SupportsClockAlignment,
    bool Supports24HourFormat,
    bool SupportsSeconds,
    bool SupportsDimming,
    IReadOnlyList<ThemeAppearanceOption> SupportedAppearances
);
