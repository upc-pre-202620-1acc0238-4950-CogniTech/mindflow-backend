using System.Text.Json;

namespace Mindflow_backend.Journal.Domain.Services;

/// <summary>
///     Interpreta la respuesta JSON del análisis de una entrada (<c>{"sentiment":…,"response":…}</c>).
///     El modelo puede envolverla en bloques de código o añadir texto alrededor, así que se
///     toma el primer objeto JSON del texto. Devuelve null si no hay un sentimiento válido.
/// </summary>
public static class EntryAnalysisParser
{
    public static (string Sentiment, string? Response)? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(raw[start..(end + 1)]);
            if (!doc.RootElement.TryGetProperty("sentiment", out var sentimentElement)
                || sentimentElement.ValueKind != JsonValueKind.String)
                return null;

            var sentiment = sentimentElement.GetString()!.Trim().ToLowerInvariant();
            if (sentiment is not ("positive" or "neutral" or "negative"))
                return null;

            string? response = null;
            if (doc.RootElement.TryGetProperty("response", out var responseElement)
                && responseElement.ValueKind == JsonValueKind.String)
                response = responseElement.GetString()?.Trim();

            return (sentiment, string.IsNullOrWhiteSpace(response) ? null : response);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
