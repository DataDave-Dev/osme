// SPDX-License-Identifier: LGPL-3.0-or-later
namespace Osme.Core.Documents;

/// <summary>
/// A clock whose every instant is after the one before. What writes the records, their comments
/// and their files shares one, so the change log keeps them in the order they happened even
/// when two fall in the same instant of the clock of the machine.
/// </summary>
public sealed class OrderedClock(TimeProvider inner) : TimeProvider
{
    private readonly Lock _instants = new();
    private static readonly TimeSpan Step = TimeSpan.FromMicroseconds(1);
    private DateTimeOffset _last;

    /// <summary>The clock itself when it already keeps the order; otherwise one that does, around it.</summary>
    public static OrderedClock Over(TimeProvider? clock) => clock as OrderedClock ?? new OrderedClock(clock ?? TimeProvider.System);

    public override DateTimeOffset GetUtcNow()
    {
        lock (_instants)
        {
            var now = inner.GetUtcNow();
            // PostgreSQL keeps microseconds: ten ticks is the smallest step it tells apart.
            _last = now - _last >= Step ? now : _last + Step;
            return _last;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        inner.CreateTimer(callback, state, dueTime, period);
}
