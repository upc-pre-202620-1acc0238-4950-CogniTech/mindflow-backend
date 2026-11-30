using Microsoft.AspNetCore.Authorization;
using Mindflow_backend.AiIntegration.Application.Services;
using Mindflow_backend.Journal.Domain.Services;
using Mindflow_backend.Shared.Infrastructure.Caching;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Mindflow_backend.Habits.Domain.Model.Aggregates;
using Mindflow_backend.Habits.Domain.Model.Entities;
using Mindflow_backend.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Mindflow_backend.Shared.Infrastructure.Security;
using Mindflow_backend.Subscriptions.Domain.Services;
namespace Mindflow_backend.Analytics.Interfaces.Rest;
[ApiController, Route("api/v1/analytics"), Authorize]
public sealed class AnalyticsController(AppDbContext db, IAiService aiService, ICacheService cache) : ControllerBase
{
    /// <summary>Resumen de los últimos 7 días redactado por la IA. Se guarda en caché hasta que cambien las entradas.</summary>
    [HttpGet("weekly-summary")]
    public async Task<IActionResult> WeeklySummary(CancellationToken ct)
    {
        var user = Id();
        var end = DateOnly.FromDateTime(DateTime.UtcNow);
        var start = end.AddDays(-6);
        // Margen de un día para clientes con zona horaria por delante de UTC
        var entries = await db.JournalEntries.AsNoTracking()
            .Where(e => e.UserId == user && e.Date >= start && e.Date <= end.AddDays(1))
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.Id)
            .ToListAsync(ct);

        var positive = entries.Count(e => e.Sentiment == "positive");
        var negative = entries.Count(e => e.Sentiment == "negative");
        var score = entries.Count == 0 ? 0 : (int)Math.Round(50 + 50.0 * (positive - negative) / entries.Count);

        string? summary = null;
        if (entries.Count > 0)
        {
            var version = entries.Max(e => (e.UpdatedAt ?? e.CreatedAt)?.UtcTicks ?? 0);
            var key = $"weekly-summary:{user}:{start:yyyyMMdd}:{entries.Count}:{version}";
            summary = (await cache.GetAsync<WeeklySummaryCache>(key, ct))?.Text;
            if (summary is null)
            {
                var generated = await aiService.GenerateWeeklySummaryAsync(entries.Select(e => e.Content), score);
                if (!string.IsNullOrWhiteSpace(generated))
                {
                    summary = generated;
                    await cache.SetAsync(key, new WeeklySummaryCache(generated), TimeSpan.FromHours(12), ct);
                }
            }
        }

        return Ok(new
        {
            from = start,
            to = end,
            journal_entries = entries.Count,
            positive,
            negative,
            neutral = entries.Count - positive - negative,
            wellbeing_score = score,
            summary
        });
    }

    /// <summary>Términos más repetidos en el diario del usuario, para la nube de palabras.</summary>
    [HttpGet("word-cloud")]
    public async Task<IActionResult> WordCloud([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int limit = 30, CancellationToken ct = default)
    {
        var user = Id();
        var start = from ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        if (start > end) return BadRequest(new { error = "El rango de fechas no es válido." });

        var entries = await db.JournalEntries.AsNoTracking()
            .Where(e => e.UserId == user && e.Date >= start && e.Date <= end)
            .OrderByDescending(e => e.Date).Take(500)
            .ToListAsync(ct);

        var words = WordFrequencyCalculator.Top(entries.SelectMany(e => new[] { e.Title, e.Content }), Math.Clamp(limit, 1, 60));
        return Ok(new
        {
            from = start,
            to = end,
            journal_entries = entries.Count,
            words = words.Select(w => new { word = w.Word, count = w.Count })
        });
    }

    private sealed record WeeklySummaryCache(string Text);

    [HttpGet("dashboard")] public async Task<IActionResult> Dashboard([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) { var user = Id(); var start = from ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)); var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow); if (start > end) return BadRequest(); var entries = await db.JournalEntries.AsNoTracking().Where(e => e.UserId == user && e.Date >= start && e.Date <= end).ToListAsync(ct); var habits = await db.Set<Habit>().AsNoTracking().Where(h => h.UserId == user && h.DeletedAt == null).Select(h => h.Id).ToListAsync(ct); var completed = await db.Set<HabitCompletionLog>().AsNoTracking().CountAsync(l => habits.Contains(l.HabitId) && l.Completed && DateOnly.FromDateTime(l.Date) >= start && DateOnly.FromDateTime(l.Date) <= end, ct); return Ok(new { from = start, to = end, journal_entries = entries.Count, sentiments = entries.GroupBy(e => e.Sentiment).ToDictionary(g => g.Key, g => g.Count()), top_categories = entries.GroupBy(e => e.Category).OrderByDescending(g => g.Count()).Take(5).Select(g => new { category = g.Key, count = g.Count() }), habit_completions = completed, active_habits = habits.Count }); }
    [HttpGet("report.csv")] public async Task<IActionResult> Csv(CancellationToken ct) { if (await RequirePremiumAsync(ct) is { } denied) return denied; var entries = await db.JournalEntries.AsNoTracking().Where(e => e.UserId == Id()).OrderByDescending(e => e.Date).ToListAsync(ct); var rows = new List<string> { "date,category,sentiment,title" }; rows.AddRange(entries.Select(e => $"{e.Date:yyyy-MM-dd},{CsvCell(e.Category)},{CsvCell(e.Sentiment)},{CsvCell(e.Title)}")); return File(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', rows)), "text/csv", "mindflow-report.csv"); }
    [HttpGet("report.pdf")] public async Task<IActionResult> Pdf(CancellationToken ct)
    {
        if (await RequirePremiumAsync(ct) is { } denied) return denied;
        var user = Id();
        var entries = await db.JournalEntries.AsNoTracking().Where(e => e.UserId == user).OrderByDescending(e => e.Date).ToListAsync(ct);
        var grouped = entries.GroupBy(e => e.Sentiment).ToDictionary(g => g.Key, g => g.Count());
        var document = Document.Create(root => root.Page(page =>
        {
            page.Size(PageSizes.A4); page.Margin(36); page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Column(c => { c.Item().Text("Reporte MindFlow").FontSize(22).SemiBold().FontColor(Colors.Blue.Darken2); c.Item().Text($"Generado: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC").FontColor(Colors.Grey.Darken1); });
            page.Content().PaddingVertical(18).Column(c =>
            {
                c.Spacing(8); c.Item().Text("Resumen emocional").FontSize(14).SemiBold();
                c.Item().Text($"Registros: {entries.Count} | Positivos: {grouped.GetValueOrDefault("positive")} | Neutrales: {grouped.GetValueOrDefault("neutral")} | Negativos: {grouped.GetValueOrDefault("negative")}");
                c.Item().PaddingTop(8).Text("Entradas del diario").FontSize(14).SemiBold();
                foreach (var entry in entries) c.Item().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingVertical(6).Column(x => { x.Item().Text($"{entry.Date:yyyy-MM-dd} - {entry.Category} - {entry.Sentiment}").SemiBold(); x.Item().Text(entry.Title); });
            });
            page.Footer().AlignCenter().Text(x => { x.Span("MindFlow - reporte personal - página "); x.CurrentPageNumber(); });
        }));
        return File(document.GeneratePdf(), "application/pdf", "mindflow-report.pdf");
    }
    /// <summary>Escapa comillas y neutraliza fórmulas (=, +, -, @) para que Excel no las ejecute.</summary>
    private static string CsvCell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>Exporting PDF/CSV reports is a Premium feature; freemium accounts get a 403.</summary>
    private async Task<IActionResult?> RequirePremiumAsync(CancellationToken ct)
    {
        var user = Id();
        var subscription = await db.Subscriptions.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == user, ct);
        return SubscriptionPlans.IsPremium(subscription)
            ? null
            : StatusCode(StatusCodes.Status403Forbidden, new { error = "La exportación de reportes es una función Premium." });
    }

    private int Id() => User.GetUserId();
}
