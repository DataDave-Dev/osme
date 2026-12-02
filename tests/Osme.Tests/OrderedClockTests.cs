// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Documents;

namespace Osme.Tests;

public class OrderedClockTests
{
    /// <summary>A clock that moves by the smallest step of .NET at every question: a tenth of what PostgreSQL tells apart.</summary>
    private sealed class TickingClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now = _now.AddTicks(1);
    }

    private sealed class StoppedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public void Two_instants_are_never_closer_than_the_microsecond_the_database_keeps()
    {
        foreach (var inner in new TimeProvider[] { new TickingClock(), new StoppedClock() })
        {
            var clock = new OrderedClock(inner);
            var instants = Enumerable.Range(0, 50).Select(_ => clock.GetUtcNow()).ToArray();

            Assert.All(instants.Zip(instants.Skip(1)), pair => Assert.True(pair.Second - pair.First >= TimeSpan.FromMicroseconds(1)));
        }
    }

    [Fact]
    public void A_clock_that_goes_back_does_not_take_the_instants_back_with_it()
    {
        var inner = new TestClock { Now = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero) };
        var clock = new OrderedClock(inner);
        var before = clock.GetUtcNow();

        inner.Now -= TimeSpan.FromHours(1);
        var after = clock.GetUtcNow();

        Assert.Equal(TimeSpan.FromMicroseconds(1), after - before);
    }

    [Fact]
    public void Many_at_once_never_get_the_same_instant()
    {
        var clock = new OrderedClock(new StoppedClock());
        var instants = new System.Collections.Concurrent.ConcurrentBag<DateTimeOffset>();

        Parallel.For(0, 2000, _ => instants.Add(clock.GetUtcNow()));

        Assert.Equal(2000, instants.Distinct().Count());
    }

    [Fact]
    public void A_clock_that_moves_on_is_followed()
    {
        var inner = new TestClock { Now = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero) };
        var clock = new OrderedClock(inner);
        clock.GetUtcNow();

        inner.Advance(TimeSpan.FromHours(1));

        Assert.Equal(inner.GetUtcNow(), clock.GetUtcNow());
    }
}
