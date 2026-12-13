using Microsoft.Extensions.Configuration;
using Npgsql;

namespace StackDuel.Data.Infrastructure;

internal static class ConnectionStringResolver
{
    public static string Resolve(string? fromCommandLine)
    {
        if (!string.IsNullOrWhiteSpace(fromCommandLine))
            return WithCredentials(fromCommandLine);

        IConfiguration configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(ConnectionStringResolver).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        string? configured = configuration.GetConnectionString("DefaultConnection");

        return string.IsNullOrWhiteSpace(configured)
            ? throw new ConnectionConfigurationException(
                "No connection string. Pass --connection, set ConnectionStrings__DefaultConnection, "
                    + "or run: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<connection>\"."
            )
            : WithCredentials(configured);
    }

    private static string WithCredentials(string connectionString)
    {
        NpgsqlConnectionStringBuilder builder = new(connectionString);

        if (!string.IsNullOrEmpty(builder.Password))
            return connectionString;

        builder.Password = EntraAccessToken.Acquire();

        return builder.ConnectionString;
    }
}