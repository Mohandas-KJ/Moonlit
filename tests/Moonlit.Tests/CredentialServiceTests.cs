using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Moonlit.Models;
using Moonlit.Services;

namespace Moonlit.Tests;

public class CredentialServiceTests : IDisposable
{
    private sealed class InMemoryCredentialStore : ICredentialStore
    {
        private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal);

        public bool WriteSecret(string targetName, string userName, string secret, string? comment = null)
        {
            _secrets[targetName] = secret;
            return true;
        }

        public string? ReadSecret(string targetName)
        {
            return _secrets.TryGetValue(targetName, out var secret) ? secret : null;
        }

        public bool DeleteSecret(string targetName)
        {
            _secrets.Remove(targetName);
            return true;
        }
    }

    private readonly string _testSettingsDir;
    private readonly SettingsService _settingsService;
    private readonly InMemoryCredentialStore _inMemoryStore;
    private readonly CredentialService _credentialService;

    public CredentialServiceTests()
    {
        _testSettingsDir = Path.Combine(Path.GetTempPath(), "MoonlitCredentialTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testSettingsDir);

        _settingsService = new SettingsService(_testSettingsDir);
        _inMemoryStore = new InMemoryCredentialStore();
        _credentialService = new CredentialService(_settingsService, _inMemoryStore, "Moonlit/TestPin");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testSettingsDir))
            {
                Directory.Delete(_testSettingsDir, true);
            }
        }
        catch
        {
            // Best effort cleanup
        }
    }

    [Fact]
    public void DefaultState_HasNoConfiguredPin()
    {
        Assert.False(_credentialService.HasConfiguredPin());
        Assert.Null(_credentialService.GetCurrentPin());
        Assert.Equal("PIN (Numeric)", _credentialService.GetCredentialTypeName());
    }

    [Fact]
    public void SetPin_WithValidLength_PersistsPinInStore_AndNotInSettingsJson()
    {
        var result = _credentialService.SetPin("9876");

        Assert.True(result);
        Assert.True(_credentialService.HasConfiguredPin());
        Assert.Equal("9876", _credentialService.GetCurrentPin());
        Assert.Equal("9876", _inMemoryStore.ReadSecret("Moonlit/TestPin"));

        if (File.Exists(_settingsService.SettingsFilePath))
        {
            var json = File.ReadAllText(_settingsService.SettingsFilePath);
            Assert.DoesNotContain("9876", json);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1")]
    [InlineData("12")]
    [InlineData("123")]
    public void SetPin_WithInvalidLengthOrEmpty_FailsAndDoesNotPersist(string? invalidPin)
    {
        var result = _credentialService.SetPin(invalidPin!);

        Assert.False(result);
        Assert.False(_credentialService.HasConfiguredPin());
        Assert.Null(_credentialService.GetCurrentPin());
    }

    [Fact]
    public void VerifyPin_ReturnsTrueForMatchingPin_AndFalseForMismatch()
    {
        _credentialService.SetPin("54321");

        Assert.True(_credentialService.VerifyPin("54321"));
        Assert.False(_credentialService.VerifyPin("12345"));
        Assert.False(_credentialService.VerifyPin(""));
        Assert.False(_credentialService.VerifyPin("5432"));
    }

    [Fact]
    public void ClearPin_RemovesConfiguredPin()
    {
        _credentialService.SetPin("8888");
        Assert.True(_credentialService.HasConfiguredPin());

        _credentialService.ClearPin();

        Assert.False(_credentialService.HasConfiguredPin());
        Assert.Null(_credentialService.GetCurrentPin());
    }

    [Fact]
    public void LegacySettingsPin_MigratesAutomaticallyToStore_AndIsRemovedFromJson()
    {
        var legacyJson = JsonSerializer.Serialize(new
        {
            loopPlayback = true,
            moonlitPin = "4321"
        });
        File.WriteAllText(_settingsService.SettingsFilePath, legacyJson);

        Assert.True(_credentialService.HasConfiguredPin());
        Assert.True(_credentialService.VerifyPin("4321"));
        Assert.Equal("4321", _inMemoryStore.ReadSecret("Moonlit/TestPin"));

        var updatedJson = File.ReadAllText(_settingsService.SettingsFilePath);
        Assert.DoesNotContain("\"moonlitPin\"", updatedJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("4321", updatedJson);
    }

    [Fact]
    public void WindowsCredentialVaultStore_RoundTripsAndDeletesSecret()
    {
        var vaultStore = new WindowsCredentialVaultStore();
        var tempTarget = "Moonlit/UnitTest_" + Guid.NewGuid().ToString("N");

        try
        {
            var service = new CredentialService(_settingsService, vaultStore, tempTarget);

            Assert.False(service.HasConfiguredPin());
            Assert.True(service.SetPin("2468"));
            Assert.True(service.HasConfiguredPin());
            Assert.True(service.VerifyPin("2468"));
            Assert.False(service.VerifyPin("0000"));

            service.ClearPin();
            Assert.False(service.HasConfiguredPin());
            Assert.Null(vaultStore.ReadSecret(tempTarget));
        }
        finally
        {
            vaultStore.DeleteSecret(tempTarget);
        }
    }
}
