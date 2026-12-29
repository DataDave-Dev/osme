// SPDX-License-Identifier: LGPL-3.0-or-later
namespace Osme.Core.Documents;

/// <summary>
/// A clock whose every instant is after the one before, unless the one of the machine is set back.
/// What writes the records, their comments and their files shares one, so the change log keeps
/// them in the order they happened even when two fall in the same instant of that clock.
/// </summary>
public sealed class OrderedClock(TimeProvider inner) : TimeProvider
{
    private readonly Lock _instants = new();
    private static readonly TimeSpan Step = TimeSpan.FromMicroseconds(1);

    /// <summary>
    /// A clock set back further than this is followed, and the order is lost once: keeping it would
    /// date everything in the future until the real hour got there. Decided by David De Leon
    /// (DataDave-Dev) on 2026-12-29.
    /// </summary>
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);
    private DateTimeOffset _last;

    /// <summary>The clock itself when it already keeps the order; otherwise one that does, around it.</summary>
    public static OrderedClock Over(TimeProvider? clock) => clock as OrderedClock ?? new OrderedClock(clock ?? TimeProvider.System);

    public override DateTimeOffset GetUtcNow()
    {
        lock (_instants)
        {
            var now = inner.GetUtcNow();
            // PostgreSQL keeps microseconds: ten ticks is the smallest step it tells apart.
            _last = now - _last >= Step || _last - now > Tolerance ? now : _last + Step;
            return _last;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        inner.CreateTimer(callback, state, dueTime, period);
}
