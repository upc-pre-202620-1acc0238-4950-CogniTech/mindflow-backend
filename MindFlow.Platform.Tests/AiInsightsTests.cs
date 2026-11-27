using Mindflow_backend.Journal.Domain.Services;
using Xunit;

namespace MindFlow.Platform.Tests;

public class EntryAnalysisParserTests
{
    [Fact]
    public void ParsesPlainJson()
    {
        var result = EntryAnalysisParser.Parse("{\"sentiment\":\"negative\",\"response\":\"Lo siento mucho.\"}");

        Assert.Equal("negative", result!.Value.Sentiment);
        Assert.Equal("Lo siento mucho.", result.Value.Response);
    }

    [Fact]
    public void ParsesJsonWrappedInCodeFencesAndNormalizesCase()
    {
        var result = EntryAnalysisParser.Parse("```json\n{ \"sentiment\": \" Positive \", \"response\": \"Qué bien.\" }\n```");

        Assert.Equal("positive", result!.Value.Sentiment);
    }

    [Fact]
    public void KeepsSentimentWhenResponseIsMissing()
    {
        var result = EntryAnalysisParser.Parse("{\"sentiment\":\"neutral\",\"response\":\"  \"}");

        Assert.Equal("neutral", result!.Value.Sentiment);
        Assert.Null(result.Value.Response);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("No puedo analizar esto")]
    [InlineData("{\"sentiment\":\"feliz\"}")]
    [InlineData("{\"sentiment\":3}")]
    [InlineData("{\"response\":\"sin sentimiento\"}")]
    [InlineData("{ roto")]
    [InlineData("{no es json}")]
    public void RejectsInvalidAnswers(string? raw) => Assert.Null(EntryAnalysisParser.Parse(raw));
}

public class WordFrequencyCalculatorTests
{
    [Fact]
    public void CountsRepeatedWordsAndSkipsStopWords()
    {
        var words = WordFrequencyCalculator.Top(
            ["El examen de mañana me preocupa porque el examen es difícil", "Otro EXAMEN más"], 10);

        Assert.Equal(("examen", 3), words[0]);
        Assert.DoesNotContain(words, w => w.Word is "porque" or "otro");
    }

    [Fact]
    public void GroupsAccentVariantsUnderTheMostCommonSpelling()
    {
        var words = WordFrequencyCalculator.Top(["presión presión presion"], 10);

        Assert.Equal(("presión", 3), Assert.Single(words));
    }

    [Fact]
    public void IgnoresShortWordsNumbersAndEmptyText()
    {
        Assert.Empty(WordFrequencyCalculator.Top(["a la 12 2026 sol", null, "   "], 10));
    }

    [Fact]
    public void RespectsTheLimit()
    {
        var words = WordFrequencyCalculator.Top(["trabajo trabajo familia familia deporte"], 2);

        Assert.Equal(2, words.Count);
    }
}
