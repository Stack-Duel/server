using Microsoft.Extensions.Configuration;
using StackDuel.Infrastructure.Settings;

namespace StackDuel.Infrastructure.Tests.Settings;

public class KeyVaultConfigurationExtensionsTests
{
    private const string KeyVaultUriKey = "KeyVault:Uri";

    [Fact]
    public void AddKeyVaultSecrets_DoesNotAddProvider_WhenUriIsAbsent()
    {
        ConfigurationManager configuration = ConfigurationWithout(KeyVaultUriKey);
        List<Uri> addedProviderUris = [];

        configuration.AddKeyVaultSecrets((_, uri) => addedProviderUris.Add(uri));

        Assert.Empty(addedProviderUris);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void AddKeyVaultSecrets_DoesNotAddProvider_WhenUriIsBlank(string keyVaultUri)
    {
        ConfigurationManager configuration = ConfigurationWith(KeyVaultUriKey, keyVaultUri);
        List<Uri> addedProviderUris = [];

        configuration.AddKeyVaultSecrets((_, uri) => addedProviderUris.Add(uri));

        Assert.Empty(addedProviderUris);
    }

    [Fact]
    public void AddKeyVaultSecrets_AddsProviderForConfiguredUri_WhenUriIsPresent()
    {
        ConfigurationManager configuration = ConfigurationWith(
            KeyVaultUriKey,
            "https://kv-sd-scrum-centralus-01.vault.azure.net/"
        );
        List<Uri> addedProviderUris = [];

        configuration.AddKeyVaultSecrets((_, uri) => addedProviderUris.Add(uri));

        Uri addedProviderUri = Assert.Single(addedProviderUris);
        Assert.Equal("https://kv-sd-scrum-centralus-01.vault.azure.net/", addedProviderUri.AbsoluteUri);
    }

    [Fact]
    public void AddKeyVaultSecrets_Throws_WhenUriIsMalformed()
    {
        ConfigurationManager configuration = ConfigurationWith(KeyVaultUriKey, "not-a-uri");

        Assert.Throws<UriFormatException>(() => configuration.AddKeyVaultSecrets((_, _) => { }));
    }

    [Fact]
    public void AddKeyVaultSecrets_ReturnsTheSameConfiguration()
    {
        ConfigurationManager configuration = ConfigurationWithout(KeyVaultUriKey);

        ConfigurationManager returned = configuration.AddKeyVaultSecrets((_, _) => { });

        Assert.Same(configuration, returned);
    }

    [Fact]
    public void AddKeyVaultSecrets_LeavesExistingConfigurationReadable_WhenUriIsAbsent()
    {
        ConfigurationManager configuration = ConfigurationWith(
            "ConnectionStrings:DefaultConnection",
            "Host=localhost;Database=stackduel"
        );

        configuration.AddKeyVaultSecrets((_, _) => { });

        Assert.Equal("Host=localhost;Database=stackduel", configuration["ConnectionStrings:DefaultConnection"]);
    }

    private static ConfigurationManager ConfigurationWith(string key, string value)
    {
        ConfigurationManager configuration = new();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value });

        return configuration;
    }

    private static ConfigurationManager ConfigurationWithout(string key)
    {
        ConfigurationManager configuration = new();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Unrelated:Key"] = "value" });

        Assert.Null(configuration[key]);

        return configuration;
    }
}