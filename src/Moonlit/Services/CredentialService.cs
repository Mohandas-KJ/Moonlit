using System;
using Moonlit.Integration;

namespace Moonlit.Services;

/// <summary>
/// Manages user authentication credentials (PIN) for Moonlit.
/// In Phase 1, stores and validates PIN via application settings while exposing an isolated service contract.
/// In Phase 2, this implementation can be switched to Windows Credential Manager (CredWrite/CredRead).
/// </summary>
public sealed class CredentialService : ICredentialService
{
    private readonly SettingsService _settingsService;

    public CredentialService(SettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
    }

    /// <inheritdoc />
    public bool HasConfiguredPin()
    {
        var settings = _settingsService.LoadSettings();
        return !string.IsNullOrWhiteSpace(settings.MoonlitPin);
    }

    /// <inheritdoc />
    public string GetCredentialTypeName() => "PIN (Numeric)";

    /// <inheritdoc />
    public bool VerifyPin(string pin)
    {
        if (string.IsNullOrEmpty(pin))
            return false;

        var currentPin = GetCurrentPin();
        if (string.IsNullOrEmpty(currentPin))
            return false;

        return string.Equals(pin.Trim(), currentPin.Trim(), StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public bool SetPin(string newPin)
    {
        if (string.IsNullOrWhiteSpace(newPin) || newPin.Trim().Length < 4)
            return false;

        var settings = _settingsService.LoadSettings();
        settings.MoonlitPin = newPin.Trim();
        _settingsService.SaveSettings(settings);
        _settingsService.LogMessage("User unlock PIN updated successfully.");
        return true;
    }

    /// <inheritdoc />
    public void ClearPin()
    {
        var settings = _settingsService.LoadSettings();
        settings.MoonlitPin = null;
        _settingsService.SaveSettings(settings);
        _settingsService.LogMessage("User unlock PIN cleared.");
    }

    /// <inheritdoc />
    public string? GetCurrentPin()
    {
        var settings = _settingsService.LoadSettings();
        return settings.MoonlitPin;
    }

    /// <inheritdoc />
    public bool PromptWindowsHelloVerification(IntPtr parentHwnd)
    {
        return WindowsIntegration.PromptWindowsHelloVerification(
            parentHwnd,
            message: "Verify your identity to manage Moonlit lock screen credentials.",
            title: "Moonlit Credential Security"
        );
    }
}
