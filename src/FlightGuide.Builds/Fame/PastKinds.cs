using System.Globalization;
using System.Text.RegularExpressions;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Builds.Fame;

/// <summary>Which articles are about something that happened long ago, or about a place that only has a past.</summary>
internal sealed partial class PastKinds(PastRules rules)
{
    private const string WikipediaEvent = "event";
    private const string WikipediaCity = "city";

    /// <param name="own">The article's own Wikidata kinds.</param>
    /// <param name="all">Those, and every broader kind above them.</param>
    /// <returns>A kind of <see cref="PastArticle"/>; null when the article makes no story about the past.</returns>
    public string? KindOf(ScoredArticle article, IReadOnlyList<string> own, IReadOnlySet<string> all)
    {
        var isReadEnough = article.Views >= rules.LeastViews && article.Length >= rules.LeastCharacters;
        if (article.Language != LocalName.English || !isReadEnough)
        {
            return null;
        }

        // A battle is under "war" as well, so only the article's own kinds say that it is about a whole war.
        var isNoStory = all.Overlaps(rules.Never) || rules.NotOneSpot.Overlaps(own) || CrimeOrCrash().IsMatch(NameAndDescription(article));
        var year = YearOf(article);
        if (isNoStory || year > rules.LatestYear)
        {
            return null;
        }

        var isAPersonsStory = rules.Persons.Overlaps(own) && article.WikipediaType == WikipediaEvent;
        if (isAPersonsStory || rules.Families.Overlaps(own))
        {
            return PastArticle.Event;
        }

        if (all.Overlaps(rules.Events))
        {
            return year is null ? null : all.Overlaps(rules.Fighting) ? PastArticle.Battle : PastArticle.Event;
        }

        var isDigSite = all.Overlaps(rules.DigSites) && article.WikipediaType != WikipediaCity;
        return isDigSite || all.Overlaps(rules.Places) ? PastArticle.PlaceWithAPast : null;
    }

    /// <summary>Without a year of its own: the latest year it names, as a person who lived from 1967 to 2007 is not from long ago.</summary>
    private static int? YearOf(ScoredArticle article) =>
        article.Year ?? YearInText().Matches(NameAndDescription(article)).Max(year => (int?)int.Parse(year.Value, CultureInfo.InvariantCulture));

    private static string NameAndDescription(ScoredArticle article) => $"{article.Title} . {article.Description}";

    [GeneratedRegex(@"(?<!\d)(1\d{3}|20\d\d)(?!\d)")]
    private static partial Regex YearInText();

    /// <summary>Wikidata does not call every murder a crime.</summary>
    [GeneratedRegex(
        @"\b(massacres?|murder(s|ed|er)?|killed|killers?|killings?|pogroms?|lynch(ed|ing|ings)?|genocide|rape|assassinat\w+"
            + @"|(bus|coach|train|plane|air|car|truck|railway|rail) (crash|disaster|accident|tragedy|collision)"
            + @"|death|disappearance|kidnapping|shootings?|stabbings?|riots?|execution)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex CrimeOrCrash();
}
