// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Access;

namespace Osme.Tests;

/// <summary>A clock the test moves by hand.</summary>
public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    private long _elapsed;

    /// <summary>The time that has passed: setting <see cref="Now"/> changes the hour, as someone who sets the clock, and not this.</summary>
    public override long GetTimestamp() => _elapsed;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    private readonly List<ManualTimer> _timers = [];

    /// <summary>Moves the clock and fires, before returning, every timer made with it that came due.</summary>
    public void Advance(TimeSpan time)
    {
        Now += time;
        _elapsed += time.Ticks;
        List<ManualTimer> due;
        lock (_timers) due = [.. _timers.Where(t => t.Due <= Now)];
        foreach (var timer in due) timer.Fire(Now);
    }

    /// <summary>
    /// Moves the clock forward to a whole second, about <paramref name="time"/> from now, firing no
    /// timer: the clock of the records does not follow one that goes back a little, and the base
    /// keeps microseconds, so only then is what was stored exactly what the clock said.
    /// </summary>
    public DateTimeOffset MoveToSecond(TimeSpan time)
    {
        var later = Now + time;
        return Now = later.AddTicks(-(later.Ticks % TimeSpan.TicksPerSecond));
    }

    // Nothing here waits for real time: a timer only fires when the test moves the clock.
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        lock (_timers) _timers.Add(timer);
        return timer;
    }

    private sealed class ManualTimer(TestClock clock, TimerCallback callback, object? state) : ITimer
    {
        private TimeSpan _period;

        public DateTimeOffset? Due { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock.Now + dueTime;
            _period = period;
            return true;
        }

        /// <summary>Once, however many periods went by, like a timer whose ticks pile up.</summary>
        public void Fire(DateTimeOffset now)
        {
            Due = _period == Timeout.InfiniteTimeSpan ? null : now + _period;
            callback(state);
        }

        public void Dispose()
        {
            lock (clock._timers) clock._timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>An empty database with the tables of the core and what the access tests keep reaching for.</summary>
public sealed class AccessDatabase : IAsyncDisposable
{
    public const string Password = "Abcdef1!";

    public TestDatabase Database { get; private init; } = null!;
    public TestClock Clock { get; private init; } = null!;
    public Sessions Sessions { get; private init; } = null!;
    public SignIn SignIn { get; private init; } = null!;

    public static async Task<AccessDatabase> CreateAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);
        var clock = new TestClock();
        var sessions = new Sessions(database.DataSource, clock);
        return new AccessDatabase
        {
            Database = database,
            Clock = clock,
            Sessions = sessions,
            SignIn = new SignIn(database.DataSource, sessions, clock),
        };
    }

    public Task<Guid> AddAccountAsync(string username, bool isActive = true) => Database.AddAccountAsync(username, isActive);

    /// <summary>The system account, created as the start of the server does. Its temporary password is not kept.</summary>
    public async Task<Guid> SystemAsync()
    {
        await SystemAccount.EnsureAsync(Database.DataSource, Clock);
        return await Database.ScalarAsync<Guid>("SELECT id FROM core.user_account WHERE is_system");
    }

    public Task<long> SessionCountAsync() => Database.ScalarAsync<long>("SELECT count(*) FROM core.session");

    public ValueTask DisposeAsync() => Database.DisposeAsync();
}

public static class TestAccounts
{
    // ponytail: accounts are inserted by hand until the task that creates them (6.1) exists.
    public static async Task<Guid> AddAccountAsync(
        this TestDatabase database, string username, bool isActive = true, bool mustChangePassword = false)
    {
        var id = Guid.CreateVersion7();
        await using var command = database.DataSource.CreateCommand("""
            INSERT INTO core.user_account
                (id, username, given_name, first_surname, password_hash, is_active, must_change_password, created_at, updated_at)
            VALUES ($1, $2, $2, 'Test', $3, $4, $5, now(), now())
            """);
        command.Parameters.AddWithValue(id);
        command.Parameters.AddWithValue(username);
        command.Parameters.AddWithValue(PasswordHasher.Hash(AccessDatabase.Password));
        command.Parameters.AddWithValue(isActive);
        command.Parameters.AddWithValue(mustChangePassword);
        await command.ExecuteNonQueryAsync();
        return id;
    }
}
