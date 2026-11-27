namespace Mindflow_backend.AiIntegration.Application.Services;

public interface IAiService
{
    Task<string> GenerateEmpathicResponseAsync(string content, string sentiment);
    /// <summary>Clasifica el sentimiento y redacta la respuesta empática en una sola llamada. Null si la IA no está disponible.</summary>
    Task<(string Sentiment, string? Response)?> AnalyzeEntryAsync(string content);
    Task<string> GenerateWeeklySummaryAsync(IEnumerable<string> contents, int score);
    Task<string> GenerateStressAdviceAsync(string stressLevel, int score, int entryCount, IEnumerable<string> habitNames);
    Task<string> GenerateHabitSuggestionsAsync(IEnumerable<string> currentHabits, int completionRate, string stressLevel, IEnumerable<string> recentJournalSnippets);
    Task<string> GenerateChatResponseAsync(IEnumerable<(string Role, string Content)> conversationHistory);
}
