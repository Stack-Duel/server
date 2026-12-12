using Azure.Identity;
using Microsoft.Extensions.Configuration;

namespace StackDuel.Infrastructure.Settings;

public static class KeyVaultConfigurationExtensions
{
    private const string KeyVaultUriKey = "KeyVault:Uri";

    public static ConfigurationManager AddKeyVaultSecrets(this ConfigurationManager configuration)
    {
        string? keyVaultUri = configuration[KeyVaultUriKey];

        if (string.IsNullOrWhiteSpace(keyVaultUri))
        {
            return configuration;
        }

        configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());

        return configuration;
    }
}