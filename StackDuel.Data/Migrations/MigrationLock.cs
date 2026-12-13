using Npgsql;
using System.Globalization;

namespace StackDuel.Data.Migrations;

public sealed class MigrationLockUnavailableException(string message) : Exception(message);

public sealed class MigrationLock : IDisposable
{
    private const long LockKey = 7_712_908_433_201_556_421;

    private readonly NpgsqlConnection _connection;

    private MigrationLock(NpgsqlConnection connection) => _connection = connection;

    public static MigrationLock Acquire(string connectionString, TimeSpan timeout)
    {
        NpgsqlConnection connection = new(connectionString);
        connection.Open();

        try
        {
            using (NpgsqlCommand lockTimeout = connection.CreateCommand())
            {
                lockTimeout.CommandText = "SELECT set_config('lock_timeout', @timeout, false)";
                lockTimeout.Parameters.AddWithValue(
                    "timeout",
                    ((int)timeout.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)
                );
                lockTimeout.ExecuteNonQuery();
            }

            using NpgsqlCommand acquire = connection.CreateCommand();
            acquire.CommandText = "SELECT pg_advisory_lock(@key)";
            acquire.Parameters.AddWithValue("key", LockKey);
            acquire.ExecuteNonQuery();

            return new MigrationLock(connection);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.LockNotAvailable)
        {
            connection.Dispose();

            throw new MigrationLockUnavailableException(
                $"Another migration run has held the database lock for longer than {timeout.TotalSeconds:0} "
                    + "seconds. Wait for it to finish, then re-run."
            );
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        using (_connection)
        {
            if (_connection.State != System.Data.ConnectionState.Open)
                return;

            using NpgsqlCommand release = _connection.CreateCommand();
            release.CommandText = "SELECT pg_advisory_unlock(@key)";
            release.Parameters.AddWithValue("key", LockKey);
            release.ExecuteNonQuery();
        }
    }
}