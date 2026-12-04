using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Moonlit.Services;

/// <summary>
/// Manages user authentication credentials (PIN) for Moonlit using
/// Windows Credential Manager (DPAPI-backed Windows Vault via CredWrite/CredRead/CredDelete).
/// </summary>
public sealed class CredentialService : ICredentialService
{
    public const string DefaultTargetName = "Moonlit/UnlockPin";
    private const string CredentialComment = "Moonlit Lock Screen Unlock PIN";
    private const string LegacySettingsPinProperty = "moonlitPin";

    private readonly SettingsService _settingsService;
    private readonly ICredentialStore _credentialStore;
    private readonly string _targetName;
    private readonly Lock _migrationLock = new();
    private bool _legacyMigrationChecked;

    public CredentialService(
        SettingsService settingsService,
        ICredentialStore? credentialStore = null,
        string targetName = DefaultTargetName)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _credentialStore = credentialStore ?? new WindowsCredentialVaultStore();
        _targetName = string.IsNullOrWhiteSpace(targetName) ? DefaultTargetName : targetName;
    }

    /// <inheritdoc />
    public bool HasConfiguredPin()
    {
        return !string.IsNullOrWhiteSpace(GetCurrentPin());
    }

    /// <inheritdoc />
    public string GetCredentialTypeName() => "PIN (Numeric)";

    /// <inheritdoc />
    public bool VerifyPin(string pin)
    {
        if (string.IsNullOrWhiteSpace(pin))
            return false;

        var currentPin = GetCurrentPin();
        if (string.IsNullOrWhiteSpace(currentPin))
            return false;

        byte[] enteredBytes = Encoding.Unicode.GetBytes(pin.Trim());
        byte[] storedBytes = Encoding.Unicode.GetBytes(currentPin.Trim());

        try
        {
            return CryptographicOperations.FixedTimeEquals(enteredBytes, storedBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(enteredBytes);
            CryptographicOperations.ZeroMemory(storedBytes);
        }
    }

    /// <inheritdoc />
    public bool SetPin(string newPin)
    {
        if (string.IsNullOrWhiteSpace(newPin) || newPin.Trim().Length < 4)
            return false;

        var normalizedPin = newPin.Trim();
        var userName = string.IsNullOrWhiteSpace(Environment.UserName) ? "MoonlitUser" : Environment.UserName;

        if (!_credentialStore.WriteSecret(_targetName, userName, normalizedPin, CredentialComment))
        {
            _settingsService.LogMessage("Failed to store unlock PIN in Windows Credential Manager.");
            return false;
        }

        RemoveLegacyPinFromSettingsFile();
        _legacyMigrationChecked = true;
        _settingsService.LogMessage("User unlock PIN saved securely in Windows Credential Manager.");
        return true;
    }

    /// <inheritdoc />
    public void ClearPin()
    {
        _credentialStore.DeleteSecret(_targetName);
        RemoveLegacyPinFromSettingsFile();
        _legacyMigrationChecked = true;
        _settingsService.LogMessage("User unlock PIN removed from Windows Credential Manager.");
    }

    /// <inheritdoc />
    public string? GetCurrentPin()
    {
        var vaultSecret = _credentialStore.ReadSecret(_targetName);
        if (!string.IsNullOrWhiteSpace(vaultSecret))
        {
            return vaultSecret;
        }

        return TryMigrateLegacyPinFromSettings();
    }

    private string? TryMigrateLegacyPinFromSettings()
    {
        lock (_migrationLock)
        {
            if (_legacyMigrationChecked)
                return null;

            _legacyMigrationChecked = true;

            try
            {
                var settingsPath = _settingsService.SettingsFilePath;
                if (!File.Exists(settingsPath))
                    return null;

                var jsonText = File.ReadAllText(settingsPath);
                if (JsonNode.Parse(jsonText) is not JsonObject root)
                    return null;

                if (!root.TryGetPropertyValue(LegacySettingsPinProperty, out var legacyNode) || legacyNode is null)
                    return null;

                var legacyPin = legacyNode.GetValue<string?>()?.Trim();
                if (string.IsNullOrWhiteSpace(legacyPin))
                {
                    root.Remove(LegacySettingsPinProperty);
                    WriteUpdatedSettingsJson(settingsPath, root);
                    return null;
                }

                var userName = string.IsNullOrWhiteSpace(Environment.UserName) ? "MoonlitUser" : Environment.UserName;
                if (_credentialStore.WriteSecret(_targetName, userName, legacyPin, CredentialComment))
                {
                    root.Remove(LegacySettingsPinProperty);
                    WriteUpdatedSettingsJson(settingsPath, root);
                    _settingsService.LogMessage("Migrated legacy unlock PIN from settings.json into Windows Credential Manager.");
                    return legacyPin;
                }
            }
            catch (Exception ex)
            {
                _settingsService.LogMessage($"Legacy PIN migration notice: {ex.Message}");
            }

            return null;
        }
    }

    private void RemoveLegacyPinFromSettingsFile()
    {
        try
        {
            var settingsPath = _settingsService.SettingsFilePath;
            if (!File.Exists(settingsPath))
                return;

            var jsonText = File.ReadAllText(settingsPath);
            if (JsonNode.Parse(jsonText) is not JsonObject root)
                return;

            if (root.Remove(LegacySettingsPinProperty))
            {
                WriteUpdatedSettingsJson(settingsPath, root);
            }
        }
        catch (Exception ex)
        {
            _settingsService.LogMessage($"Could not strip legacy PIN property from settings.json: {ex.Message}");
        }
    }

    private static void WriteUpdatedSettingsJson(string settingsPath, JsonObject root)
    {
        var tempPath = settingsPath + ".tmp";
        var formatted = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(tempPath, formatted);
        File.Move(tempPath, settingsPath, overwrite: true);
    }
}
