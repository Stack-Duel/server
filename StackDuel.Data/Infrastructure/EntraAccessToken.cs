using Azure.Core;
using Azure.Identity;

namespace StackDuel.Data.Infrastructure;

internal static class EntraAccessToken
{
    private const string PostgresFlexibleServerScope = "https://ossrdbms-aad.database.windows.net/.default";

    public static string Acquire()
    {
        try
        {
            AccessToken token = new DefaultAzureCredential().GetToken(
                new TokenRequestContext([PostgresFlexibleServerScope])
            );

            return token.Token;
        }
        catch (CredentialUnavailableException exception)
        {
            throw new ConnectionConfigurationException(
                "The connection string carries no password, so the database is expected to accept a "
                    + "Microsoft Entra access token, but no managed identity or developer credential was "
                    + "available to request one. Supply a password in the connection string to use "
                    + "password authentication instead.",
                exception
            );
        }
    }
}