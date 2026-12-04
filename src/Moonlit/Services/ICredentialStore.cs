namespace Moonlit.Services;

/// <summary>
/// Abstraction for reading, writing, and deleting user credentials in secure backing storage.
/// </summary>
public interface ICredentialStore
{
    /// <summary>
    /// Persists a secret string under the specified credential target name.
    /// </summary>
    bool WriteSecret(string targetName, string userName, string secret, string? comment = null);

    /// <summary>
    /// Retrieves a stored secret string for the specified credential target name, or null if not found.
    /// </summary>
    string? ReadSecret(string targetName);

    /// <summary>
    /// Deletes the credential entry for the specified target name if it exists.
    /// </summary>
    bool DeleteSecret(string targetName);
}
