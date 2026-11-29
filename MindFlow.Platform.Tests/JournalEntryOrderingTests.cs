using Mindflow_backend.Journal.Domain.Entities;
using Mindflow_backend.Journal.Domain.Services;
using Xunit;

namespace MindFlow.Platform.Tests;

public class JournalEntryOrderingTests
{
    private static JournalEntry Entry(int id, int day, int hour) => new()
    {
        Id = id,
        Date = new DateOnly(2026, 11, day),
        CreatedAt = new DateTimeOffset(2026, 11, day, hour, 0, 0, TimeSpan.Zero)
    };

    private static readonly JournalEntry[] Entries =
        [Entry(1, 28, 9), Entry(2, 29, 8), Entry(3, 29, 12), Entry(4, 29, 18), Entry(5, 29, 20)];

    [Fact]
    public void DateDescendingReturnsTheNewestOfTheDayFirst()
    {
        var ids = JournalEntryOrdering.Apply(Entries.AsQueryable(), "date", ascending: false)
            .Take(3).Select(e => e.Id);

        Assert.Equal([5, 4, 3], ids);
    }

    [Fact]
    public void DateAscendingKeepsChronologicalOrder()
    {
        var ids = JournalEntryOrdering.Apply(Entries.Reverse().AsQueryable(), "date", ascending: true)
            .Select(e => e.Id);

        Assert.Equal([1, 2, 3, 4, 5], ids);
    }

    [Fact]
    public void EntriesCreatedAtTheSameInstantAreOrderedById()
    {
        var ids = JournalEntryOrdering
            .Apply(new[] { Entry(7, 29, 8), Entry(8, 29, 8) }.AsQueryable(), null, ascending: false)
            .Select(e => e.Id);

        Assert.Equal([8, 7], ids);
    }
}
