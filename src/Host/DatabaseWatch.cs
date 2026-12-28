// SPDX-License-Identifier: LGPL-3.0-or-later
using Npgsql;

namespace Osme.Host;

/// <summary>
/// Tells when the database of a Windows installation is gone. When PostgreSQL falls, its service
/// says it stopped well, and Windows does not start it again; it does when OSME, which needs it, is
/// the one that falls (change 0-5-1, decision 19).
/// </summary>
public static class DatabaseWatch
{
    /// <summary>With <see cref="Every"/>, the minute that was decided.</summary>
    private const int FailuresToBeGone = 6;

    public static readonly TimeSpan Every = TimeSpan.FromSeconds(10);

    /// <summary>Looks at the database until it has been away for a whole minute; then tells, and ends.</summary>
    public static async Task UntilGoneAsync(string connectionString, TimeSpan every, Action gone, CancellationToken stopping)
    {
        // Of its own: with the shared ones all in use, the database would seem to be away.
        var alone = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false, Timeout = 5 }.ConnectionString;
        try
        {
            for (var failures = 0; failures < FailuresToBeGone;)
            {
                await Task.Delay(every, stopping);
                failures = await AnswersAsync(alone, stopping) ? 0 : failures + 1;
            }
            gone();
        }
        catch (OperationCanceledException)
        {
            // The server is stopping.
        }
    }

    private static async Task<bool> AnswersAsync(string connectionString, CancellationToken stopping)
    {
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(stopping);
            return true;
        }
        catch (PostgresException)
        {
            // It says no, so it is there.
            return true;
        }
        catch (NpgsqlException)
        {
            return false;
        }
    }
}
