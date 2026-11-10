using System.IO;
using Moonlit.Models;
using Moonlit.Services;

namespace Moonlit.Tests;

public class CredentialServiceTests : IDisposable
{
    private readonly string _testSettingsDir;
    private readonly SettingsService _settingsService;
    private readonly CredentialService _credentialService;

    public CredentialServiceTests()
    {
        _testSettingsDir = Path.Combine(Path.GetTempPath(), "MoonlitCredentialTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testSettingsDir);

        _settingsService = new SettingsService(_testSettingsDir);
        _credentialService = new CredentialService(_settingsService);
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
    public void SetPin_WithValidLength_PersistsPinSuccessfully()
    {
        var result = _credentialService.SetPin("9876");

        Assert.True(result);
        Assert.True(_credentialService.HasConfiguredPin());
        Assert.Equal("9876", _credentialService.GetCurrentPin());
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
}
