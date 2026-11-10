using System;

namespace Moonlit.Services;

/// <summary>
/// Defines operations for managing user authentication credentials in Moonlit.
/// Provides a unified credential contract ready for Phase 2 Windows Credential Manager integration.
/// </summary>
public interface ICredentialService
{
    /// <summary>
    /// Checks whether an unlock PIN has been configured.
    /// </summary>
    bool HasConfiguredPin();

    /// <summary>
    /// Gets the display name of the configured credential type (e.g. "PIN").
    /// </summary>
    string GetCredentialTypeName();

    /// <summary>
    /// Verifies if the provided PIN matches the saved PIN.
    /// </summary>
    bool VerifyPin(string pin);

    /// <summary>
    /// Saves a new unlock PIN.
    /// </summary>
    bool SetPin(string newPin);

    /// <summary>
    /// Removes the configured PIN.
    /// </summary>
    void ClearPin();

    /// <summary>
    /// Gets the current PIN, or null if not set.
    /// </summary>
    string? GetCurrentPin();

    /// <summary>
    /// Invokes native Windows Hello / Windows Security verification for identity confirmation.
    /// </summary>
    bool PromptWindowsHelloVerification(IntPtr parentHwnd);
}
