using System.Globalization;
using System.Text;

namespace Mindflow_backend.Journal.Domain.Services;

/// <summary>
///     Cuenta los términos recurrentes del diario para la nube de palabras. Conserva las tildes
///     en la palabra que se muestra, pero agrupa y filtra sin distinguirlas. Se ignoran palabras
///     de menos de 4 letras, números y palabras vacías en español e inglés.
/// </summary>
public static class WordFrequencyCalculator
{
    private const int MinLength = 4;

    private static readonly HashSet<string> StopWords = new(
        ("ademas ahora algo alguien algun alguna algunas alguno algunos alla alli antes aquel aquella aqui " +
         "asi aunque bastante cada casi como conmigo contra cual cuales cualquier cuando cuanto demas " +
         "desde despues donde durante ella ellas ellos entonces entre eres esas esos esta estaba estaban " +
         "estado estais estamos estan estar estas este estos estoy estuve estuvo fuera fueron fuimos " +
         "gran habia habian hace hacen hacer hacia haciendo hago hasta haber hemos hubo igual " +
         "luego mas me mientras misma mismas mismo mismos mucha muchas mucho muchos muy nada nadie " +
         "ninguna ninguno nosotros nuestra nuestro nunca otra otras otro otros para pero poca poco " +
         "porque pues puede pueden puedo quien quienes quiero quiere sabe sea sean segun ser seria " +
         "siempre siendo siento siente sigo sino sobre solo somos soy suyo tal tambien tampoco tan " +
         "tanta tanto tarde tenemos tener tengo tenia tenian tiene tienen toda todas todavia todo " +
         "todos tras tuve tuvo unas unos usted ustedes vamos veces verdad vez voy " +
         "about after again also because been before being could does doing down during each from " +
         "further have having here into just more most only other over same should some such than " +
         "that their them then there these they this those through under until very were what when " +
         "where which while will with would your feel feeling felt today check")
        .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public static IReadOnlyList<(string Word, int Count)> Top(IEnumerable<string?> texts, int limit)
    {
        // clave sin tildes -> (conteo total, conteo por forma escrita)
        var counts = new Dictionary<string, Dictionary<string, int>>();

        foreach (var text in texts)
        {
            foreach (var word in Split(text))
            {
                if (word.Length < MinLength)
                    continue;
                var key = RemoveDiacritics(word);
                if (StopWords.Contains(key))
                    continue;

                if (!counts.TryGetValue(key, out var forms))
                    counts[key] = forms = new Dictionary<string, int>();
                forms[word] = forms.GetValueOrDefault(word) + 1;
            }
        }

        return counts.Values
            .Select(forms => (
                Word: forms.OrderByDescending(f => f.Value).ThenByDescending(f => f.Key, StringComparer.Ordinal).First().Key,
                Count: forms.Values.Sum()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Word, StringComparer.Ordinal)
            .Take(limit)
            .ToList();
    }

    private static IEnumerable<string> Split(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            yield break;

        var buffer = new StringBuilder();
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormC))
        {
            if (char.IsLetter(c))
            {
                buffer.Append(c);
                continue;
            }

            if (buffer.Length > 0)
                yield return buffer.ToString();
            buffer.Clear();
        }

        if (buffer.Length > 0)
            yield return buffer.ToString();
    }

    private static string RemoveDiacritics(string word)
    {
        var builder = new StringBuilder(word.Length);
        foreach (var c in word.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
