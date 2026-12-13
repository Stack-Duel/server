using Azure.Identity;
using Microsoft.Extensions.Configuration;

namespace StackDuel.Infrastructure.Settings;

public static class KeyVaultConfigurationExtensions
{
    private const string KeyVaultUriKey = "KeyVault:Uri";

    public static ConfigurationManager AddKeyVaultSecrets(this ConfigurationManager configuration) =>
        configuration.AddKeyVaultSecrets(AddAzureKeyVaultProvider);

    internal static ConfigurationManager AddKeyVaultSecrets(
        this ConfigurationManager configuration,
        Action<ConfigurationManager, Uri> addProvider
    )
    {
        string? keyVaultUri = configuration[KeyVaultUriKey];

        if (string.IsNullOrWhiteSpace(keyVaultUri))
        {
            return configuration;
        }

        addProvider(configuration, new Uri(keyVaultUri));

        return configuration;
    }

    private static void AddAzureKeyVaultProvider(ConfigurationManager configuration, Uri keyVaultUri) =>
        configuration.AddAzureKeyVault(keyVaultUri, new DefaultAzureCredential());
}