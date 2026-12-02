// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Npgsql;
using static Osme.Tests.AttachmentsTests;

namespace Osme.Tests;

/// <summary>
/// What is left of an attachment when two things happen at once or the base goes away while it
/// confirms (change 0-3-3, decision 27, points 15 and 16). Each is provoked on the real PostgreSQL:
/// a row held by another transaction, a commit made slow by a trigger, a connection cut on the way.
/// </summary>
public class AttachmentFailureTests
{
    private static async Task UntilAsync(Func<Task<bool>> happened)
    {
        for (var turn = 0; turn < 200; turn++)
        {
            if (await happened()) return;
            await Task.Delay(50);
        }
        Assert.Fail("What the test waited for did not happen in ten seconds.");
    }

    [Fact]
    public async Task A_file_discarded_while_its_internal_note_is_published_is_removed_as_of_an_internal_note()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);
        var file = await UploadedAsync(agent, id, "una.png", Png, pending: true);

        // The note is being published by another transaction, which holds the row of the file.
        Task<(HttpStatusCode Status, JsonElement Body)> removal;
        await using (var connection = await server.Database.DataSource.OpenConnectionAsync())
        await using (var publishing = await connection.BeginTransactionAsync())
        {
            await using (var publish = new NpgsqlCommand("""
                WITH note AS (
                    INSERT INTO core.comment (id, document_key, record_id, company_id, body, is_internal, created_at, created_by)
                    SELECT gen_random_uuid(), document_key, record_id, company_id, 'interna', true, now(), created_by
                    FROM core.attachment WHERE id = $1 RETURNING id)
                UPDATE core.attachment SET is_pending = false, comment_id = (SELECT id FROM note) WHERE id = $1
                """, connection, publishing))
            {
                publish.Parameters.AddWithValue(Guid.Parse(file));
                Assert.Equal(1, await publish.ExecuteNonQueryAsync());
            }

            // Whoever discards it meanwhile waits for that row, having seen it without its note.
            removal = RemoveAsync(agent, id, file);
            await UntilAsync(async () => await server.Database.ScalarAsync<long>("SELECT count(*) FROM pg_locks WHERE NOT granted") > 0);
            Assert.False(removal.IsCompleted);
            await publishing.CommitAsync();
        }

        Assert.Equal(HttpStatusCode.OK, (await removal).Status);
        var marks = await server.Database.ScalarAsync<string>($"""
            SELECT string_agg(action || ':' || coalesce(changes -> 0 ->> 'internal', 'false'), ',' ORDER BY occurred_at, id)
            FROM core.change_log WHERE record_id = '{Guid.Parse(id)}' AND action = 'detach'
            """);
        Assert.Equal("detach:true", marks);
    }

    /// <summary>Makes the confirmation of every attachment do something first: wait, or fail.</summary>
    private static async Task AtCommitAsync(TestDatabase database, string does)
    {
        await using var command = database.DataSource.CreateCommand($"""
            CREATE FUNCTION public.at_commit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN {does} RETURN NULL; END $$;
            CREATE CONSTRAINT TRIGGER tg_test_at_commit AFTER INSERT ON core.attachment
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.at_commit();
            """);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task A_connection_cut_while_an_attachment_is_confirmed_leaves_its_file_with_its_row()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var wire = new Wire(database.ConnectionString);
        await using var app = new OsmeApp(wire.ConnectionString, Repo.TalkPackages);
        var administrator = await app.AdministratorAsync();
        var id = await CreateAsync(administrator);
        await AtCommitAsync(database, "PERFORM pg_sleep(2);");

        var upload = UploadAsync(administrator, id, "foto.png", Png);
        await UntilAsync(async () => await database.ScalarAsync<long>(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event = 'PgSleep'") > 0);
        wire.Cut();

        // The server never learnt whether it was kept: it says it failed, and deletes nothing.
        Assert.Equal(HttpStatusCode.InternalServerError, (await upload).Status);
        // The base went on and kept the row: its file is there for it.
        await UntilAsync(async () => await database.ScalarAsync<long>("SELECT count(*) FROM core.attachment") == 1);
        var row = await database.ScalarAsync<Guid>("SELECT id FROM core.attachment");
        var file = Assert.Single(Directory.GetFiles(Path.Combine(app.DataPath, "attachments")));
        Assert.Equal(row.ToString("D"), Path.GetFileName(file));
        Assert.Equal(Png, await File.ReadAllBytesAsync(file));
    }

    [Fact]
    public async Task An_attachment_the_base_refuses_to_confirm_leaves_neither_row_nor_file()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        await AtCommitAsync(server.Database, "RAISE EXCEPTION 'refused at the very end';");

        var refused = await UploadAsync(server.Administrator, id, "foto.png", Png);

        Assert.Equal(HttpStatusCode.InternalServerError, refused.Status);
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    /// <summary>What goes between the server and its base, so that a test can cut it.</summary>
    private sealed class Wire : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> _open = [];
        private readonly CancellationTokenSource _stop = new();
        private readonly string _host;
        private readonly int _port;

        public Wire(string connectionString)
        {
            var real = new NpgsqlConnectionStringBuilder(connectionString);
            (_host, _port) = (real.Host!, real.Port);
            _listener.Start();
            // No encryption on this stretch, so that the server does not look at the name it dialled.
            ConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Host = "127.0.0.1", Port = ((IPEndPoint)_listener.LocalEndpoint).Port, SslMode = SslMode.Disable,
            }.ToString();
            _ = AcceptAsync();
        }

        public string ConnectionString { get; }

        private async Task AcceptAsync()
        {
            try
            {
                while (true)
                {
                    var near = await _listener.AcceptTcpClientAsync(_stop.Token);
                    var far = new TcpClient();
                    await far.ConnectAsync(_host, _port, _stop.Token);
                    lock (_open) _open.AddRange([near, far]);
                    _ = PumpAsync(near, far);
                    _ = PumpAsync(far, near);
                }
            }
            catch (Exception stopped) when (stopped is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                // The test is over.
            }
        }

        private static async Task PumpAsync(TcpClient from, TcpClient to)
        {
            try
            {
                await from.GetStream().CopyToAsync(to.GetStream());
            }
            catch (Exception cut) when (cut is IOException or ObjectDisposedException or InvalidOperationException)
            {
                // Cut, or closed by one end.
            }
            finally
            {
                to.Dispose();
            }
        }

        /// <summary>Closes every connection that goes through, as a network that falls does.</summary>
        public void Cut()
        {
            lock (_open)
            {
                foreach (var end in _open) end.Dispose();
                _open.Clear();
            }
        }

        public ValueTask DisposeAsync()
        {
            _stop.Cancel();
            _listener.Stop();
            Cut();
            return ValueTask.CompletedTask;
        }
    }
}
