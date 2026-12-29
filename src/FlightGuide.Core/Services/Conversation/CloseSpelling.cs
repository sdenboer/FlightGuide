namespace FlightGuide.Core.Services.Conversation;

/// <summary>Names that speech recognition got a little wrong: "Aepoldorn" is Apeldoorn.</summary>
internal static class CloseSpelling
{
    /// <summary>A name this short is not guessed at: too many others are one letter off.</summary>
    private const int LeastLetters = 4;

    /// <summary>A name is spelled close when at most a third of its letters differ.</summary>
    private const int LettersPerAllowedMistake = 3;

    /// <summary>How many letters differ; null when that is too many. Both names in small letters.</summary>
    public static int? Mistakes(string wanted, string name)
    {
        if (wanted.Length < LeastLetters)
        {
            return null;
        }

        var allowed = Math.Max(1, wanted.Length / LettersPerAllowedMistake);
        var mistakes = SpellingDistance(wanted, name, allowed);
        return mistakes <= allowed ? mistakes : null;
    }

    /// <summary>
    /// How many letters differ: added, dropped, changed or two swapped (optimal string alignment). Stops counting past
    /// <paramref name="most"/> and then answers more than that.
    /// </summary>
    private static int SpellingDistance(string a, string b, int most)
    {
        if (Math.Abs(a.Length - b.Length) > most)
        {
            return most + 1;
        }

        var rows = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
        {
            rows[i, 0] = i;
        }

        for (var j = 0; j <= b.Length; j++)
        {
            rows[0, j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            var rowBest = int.MaxValue;
            for (var j = 1; j <= b.Length; j++)
            {
                var change = a[i - 1] == b[j - 1] ? 0 : 1;
                var best = Math.Min(Math.Min(rows[i - 1, j] + 1, rows[i, j - 1] + 1), rows[i - 1, j - 1] + change);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    best = Math.Min(best, rows[i - 2, j - 2] + 1);
                }

                rows[i, j] = best;
                rowBest = Math.Min(rowBest, best);
            }

            if (rowBest > most)
            {
                return most + 1;
            }
        }

        return rows[a.Length, b.Length];
    }
}
