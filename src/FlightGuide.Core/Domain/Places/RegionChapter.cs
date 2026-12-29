using System.Collections.Immutable;

namespace FlightGuide.Core.Domain.Places;

/// <summary>What the article about a landscape, province, state or country says about one topic: enough for one story.</summary>
/// <param name="Topic">One of <see cref="Topics"/>, <see cref="Introduction"/>, or the kind of a <see cref="PastArticle"/>.</param>
public sealed record RegionChapter(ArticleTitle Article, string Topic, string Text)
{
    /// <summary>The text of its first section, without the title: to read aloud word for word.</summary>
    public string Beginning { get; init; } = Text;

    /// <summary>For an article that has no chapter about any topic.</summary>
    public const string Introduction = "introduction";

    /// <summary>A shorter text has too little for a story: a small model then makes up the rest.</summary>
    private const int FewestCharacters = 600;

    /// <summary>For a long story. Some long articles are mostly tables and lists, which are not in the text.</summary>
    private const int FewestCharactersOfAStory = 3000;

    /// <summary>More makes the story slower and dearer. A longer article loses its middle.</summary>
    private const int MostCharactersOfAStory = 20000;

    /// <summary>What comes after the story in an article.</summary>
    private static readonly HashSet<string> TitlesAfterTheStory = new(StringComparer.OrdinalIgnoreCase)
    {
        "See also", "References", "Notes", "Further reading", "External links", "Bibliography", "Sources", "Citations", "Gallery",
        "Legacy in popular culture", "In popular culture",
    };

    public const string Past = "past";
    private const string Nature = "nature";
    private const string People = "people";

    /// <summary>These chapters are often lists of rivers and heights: the dullest stories.</summary>
    public const string Land = "land";

    /// <summary>The guide goes through these in this order, and then starts again.</summary>
    public static readonly ImmutableArray<string> TopicsInTurn = [Past, Nature, People];

    public static readonly IReadOnlyList<string> Topics = [.. TopicsInTurn, Land];

    private const int MainSectionLevel = 2;

    /// <summary>The topic of a section with one of <see cref="DullWords"/> in its title, and of everything under it.</summary>
    private const string Dull = "dull";

    /// <summary>A section with one of these words in its title makes a dull story, or is not about the region at all.</summary>
    private static readonly HashSet<string> DullWords = Words(
        "government governance administration administrative politics political parliament elections law military foreign relations rights "
        + "demographics demography population religion economy economic industry trade agriculture energy resources mining tourism transport "
        + "transportation infrastructure science education health sport sports media television radio climate weather temperature precipitation "
        + "parks protected conservation cities towns municipalities districts divisions list lists see references notes citations sources "
        + "bibliography reading links gallery film cinema");

    /// <summary>The first one that fits counts: "Geology and geological history" is about the land.</summary>
    private static readonly IReadOnlyList<(string Topic, HashSet<string> Words)> TopicWords =
    [
        (Land, Words("geology geography landscape landscapes topography geomorphology volcanoes glaciers rivers hydrology")),
        (Nature, Words("nature wildlife flora fauna ecology biodiversity vegetation animals plants birds mammals ecoregions")),
        (Past, Words("history prehistory prehistoric historical archaeology archaeological paleontology exploration discovery expedition expeditions settlement antiquity")),
        (People, Words("people peoples indigenous culture cultures mythology legends folklore traditions")),
    ];

    /// <summary>
    /// One chapter for each topic that the article says enough about. A section is about the topic that a word in its title names; without
    /// such a word it is about the same as the section it is in.
    /// </summary>
    public static IReadOnlyList<RegionChapter> AllIn(ArticleTitle article, IReadOnlyList<ArticleSection> sections)
    {
        var sectionsOfTopic = Topics.ToDictionary(topic => topic, _ => new List<ArticleSection>());
        var topicAtLevel = new Dictionary<int, string?>();
        foreach (var section in sections.Where(section => section.Title.Length > 0))
        {
            var topic = TopicOf(section, topicAtLevel);
            if (topic is not (null or Dull) && section.Text.Length > 0)
            {
                sectionsOfTopic[topic].Add(section);
            }
        }

        var chapters = Topics
            .Select(topic => ChapterOf(article, topic, sectionsOfTopic[topic]))
            .Where(chapter => chapter.Text.Length >= FewestCharacters)
            .Select(chapter => chapter with { Text = ArticleText.Cut(chapter.Text, ArticleText.MostCharacters) })
            .ToList();
        var introduction = sections.FirstOrDefault(section => section.Title.Length == 0)?.Text ?? "";
        return chapters.Count == 0 && introduction.Length > 0
            ? [new RegionChapter(article, Introduction, ArticleText.Cut(introduction, ArticleText.MostCharacters))]
            : chapters;
    }

    private static RegionChapter ChapterOf(ArticleTitle article, string topic, IReadOnlyList<ArticleSection> sections) =>
        new(article, topic, string.Join('\n', sections.Select(section => $"{section.Title}: {section.Text}"))) { Beginning = FirstTextIn(sections) };

    private static string FirstTextIn(IEnumerable<ArticleSection> sections) => sections.FirstOrDefault(section => section.Text.Length > 0)?.Text ?? "";

    /// <summary>The whole article as one story, or nothing when it has too little text.</summary>
    public static IReadOnlyList<RegionChapter> StoryOf(ArticleTitle article, string kind, IReadOnlyList<ArticleSection> sections)
    {
        var parts = sections
            .TakeWhile(section => section.Level > MainSectionLevel || !TitlesAfterTheStory.Contains(section.Title))
            .Select(section => section.Title.Length == 0 ? section.Text : $"{section.Title}:\n{section.Text}");
        var text = ArticleText.BeginningAndEnd(string.Join('\n', parts), MostCharactersOfAStory);
        return text.Length < FewestCharactersOfAStory ? [] : [new RegionChapter(article, kind, text) { Beginning = FirstTextIn(sections) }];
    }

    private static string? TopicOf(ArticleSection section, Dictionary<int, string?> topicAtLevel)
    {
        var words = Words(section.Title.ToLowerInvariant());
        var topicAbove = topicAtLevel.GetValueOrDefault(section.Level - 1);
        var isDull = topicAbove == Dull || words.Overlaps(DullWords);
        var topic = isDull ? Dull : TopicWords.FirstOrDefault(entry => words.Overlaps(entry.Words)).Topic ?? topicAbove;
        topicAtLevel[section.Level] = topic;
        return topic;
    }

    private static HashSet<string> Words(string text) => [.. text.Split([' ', ',', '-', '–', ':', '(', ')', '/'], StringSplitOptions.RemoveEmptyEntries)];
}
