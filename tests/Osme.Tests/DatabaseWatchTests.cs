// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Host;

namespace Osme.Tests;

/// <summary>What tells that the database is gone, so that Windows starts it again (change 0-5-1, decision 19).</summary>
public class DatabaseWatchTests
{
    private static readonly TimeSpan Often = TimeSpan.FromMilliseconds(20);

    [Fact]
    public async Task A_database_that_stays_away_is_told_once()
    {
        var told = 0;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        await DatabaseWatch.UntilGoneAsync("Host=127.0.0.1;Port=1;Database=osme;Username=osme;Timeout=2", Often, () => told++, limit.Token);

        Assert.Equal(1, told);
        Assert.False(limit.IsCancellationRequested);
    }

    [Theory]
    [InlineData("")]
    // It answers, although it lets nobody in: it is there, and starting it again would mend nothing.
    [InlineData(";Password=wrong;Username=nobody")]
    public async Task One_that_answers_is_never_told(string more)
    {
        await using var database = await TestDatabase.CreateAsync();
        var told = 0;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        await DatabaseWatch.UntilGoneAsync(database.ConnectionString + more, Often, () => told++, limit.Token);

        Assert.Equal(0, told);
        Assert.True(limit.IsCancellationRequested);
    }
}
