using Mindflow_backend.Journal.Domain.Entities;

namespace Mindflow_backend.Journal.Domain.Services;

public static class JournalEntryOrdering
{
    /// <summary>
    /// Ordena por fecha del diario o por creación. La fecha no tiene hora, así que dentro de un
    /// mismo día se desempata por creación (y por id) en el mismo sentido; sin esto, un límite
    /// devolvía las entradas más antiguas del día en lugar de las recientes.
    /// </summary>
    public static IQueryable<JournalEntry> Apply(IQueryable<JournalEntry> query, string? sort, bool ascending)
    {
        if (sort?.ToLower() == "date")
            return ascending
                ? query.OrderBy(e => e.Date).ThenBy(e => e.CreatedAt).ThenBy(e => e.Id)
                : query.OrderByDescending(e => e.Date).ThenByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id);

        return ascending
            ? query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            : query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id);
    }
}
