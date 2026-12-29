using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Data;

/// <summary>
/// The places with a big outline that were found a moment ago, by their row in the map: the lookups ask for the same huge island every
/// second, and reading it takes far longer than all the other places together. It holds a limited number of points, forgets what is not
/// asked for any more (you flew on, or the plane was moved), and forgets everything when the map file changes. Used by several lookups
/// at the same time.
/// </summary>
internal sealed class BigOutlines
{
    public const int BigFromPoints = 500;

    /// <summary>16 bytes each: at most 16 MB.</summary>
    public const int MostPoints = 1_000_000;

    /// <summary>A few lookups ask every second, so this is about half a minute.</summary>
    public const int ForgottenAfterQuestions = 100;

    private readonly Lock gate = new();
    private readonly Dictionary<long, Remembered> byRow = [];
    private MapFileVersion? version;
    private long questions;
    private int points;

    public int Points
    {
        get { lock (gate) { return points; } }
    }

    /// <summary>What is remembered of this version of the map file, for one question.</summary>
    public IReadOnlyDictionary<long, Place> ForQuestion(MapFileVersion current)
    {
        lock (gate)
        {
            if (current != version)
            {
                ForgetEverything();
                version = current;
            }

            questions++;
            foreach (var (row, old) in byRow.Where(entry => questions - entry.Value.LastFoundAt > ForgottenAfterQuestions).ToList())
            {
                byRow.Remove(row);
                points -= old.Place.Points.Count;
            }

            return byRow.ToDictionary(entry => entry.Key, entry => entry.Value.Place);
        }
    }

    /// <summary>Remembers a place that was found in this version of the map file, when its outline is big.</summary>
    public void Found(MapFileVersion inVersion, long row, Place place)
    {
        var size = place.Points.Count;
        if (size is < BigFromPoints or > MostPoints)
        {
            return;
        }

        lock (gate)
        {
            if (inVersion != version)
            {
                return;                                              // the file was replaced in the meantime
            }

            if (!byRow.ContainsKey(row))
            {
                if (points + size > MostPoints)
                {
                    ForgetEverything();
                }

                points += size;
            }

            byRow[row] = new Remembered(place, questions);
        }
    }

    private void ForgetEverything()
    {
        byRow.Clear();
        points = 0;
    }

    private readonly record struct Remembered(Place Place, long LastFoundAt);
}
