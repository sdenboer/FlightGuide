using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlightGuide.Core.Domain.Data;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Articles;

/// <summary>
/// The texts and pictures of Wikipedia articles, from Wikipedia's own API, each kept in a file. As its rules ask, the app says what it is
/// and where to find its maker in the User-Agent, sends one request at a time, and waits when Wikipedia says so.
/// </summary>
internal sealed class WikipediaArticles(string folder, IClock clock, HttpMessageHandler? handler = null, ActivityLog? log = null) : IArticleTexts
{

    private const string TextExtension = ".json";
    private const string PictureExtension = ".picture";
    private const string HalfWritten = ".part";

    /// <summary>Wikipedia gives at most this many introductions in one request.</summary>
    private const int MostIntroductions = 20;

    /// <summary>Asks for the text of articles, without its markup.</summary>
    private const string PlainText = "prop=extracts&explaintext=1";

    /// <summary>One of the few widths that Wikipedia has ready; it limits how often you can ask for another one.</summary>
    private const int PictureWidth = 500;

    private const int MostPictureBytes = 2_000_000;

    /// <summary>What the sim's browser of 2016 can show.</summary>
    private static readonly string[] PictureTypes = ["image/jpeg", "image/png", "image/gif"];

    /// <summary>Articles change; after this long a text or a picture is fetched again.</summary>
    private static readonly TimeSpan KeptFor = TimeSpan.FromDays(365);

    /// <summary>The page can remove the texts while the background is saving one.</summary>
    private readonly Lock files = new();

    private readonly HttpClient http = Client(handler);

    public int MostTitlesAtOnce => MostIntroductions;

    private static HttpClient Client(HttpMessageHandler? handler)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.Timeout = TimeSpan.FromSeconds(15);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(AppVersion.UserAgent);
        return client;
    }

    // ----- the files
    public ArticleText? Saved(ArticleTitle article) => Saved(article, TextExtension)?.Text;

    private SavedArticle? Saved(ArticleTitle article, string extension)
    {
        // Windows sees "Blue Lake" and "Blue lake" as one file, but they can be two articles: the title in the file decides.
        var saved = Read(PathOf(article, extension));
        return saved?.Title == article.Title && clock.Now - saved.FetchedAt < KeptFor ? saved : null;
    }

    /// <summary>Null without a file, or when it is damaged (the computer went off while it was written): it is fetched again.</summary>
    private SavedArticle? Read(string path)
    {
        lock (files)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<SavedArticle>(File.ReadAllText(path));
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public SavedArticles AllSaved()
    {
        lock (files)
        {
            var texts = FilesInLanguageFolders("*" + TextExtension);
            var pictures = FilesInLanguageFolders("*" + PictureExtension);
            return new SavedArticles(texts.Count, texts.Concat(pictures).Sum(file => file.Length));
        }
    }

    public void RemoveSaved()
    {
        lock (files)
        {
            string[] ours = [TextExtension, PictureExtension, TextExtension + HalfWritten, PictureExtension + HalfWritten];
            foreach (var file in ours.SelectMany(extension => FilesInLanguageFolders("*" + extension)))
            {
                file.Delete();
            }
        }
    }

    private List<FileInfo> FilesInLanguageFolders(string pattern) => Directory.Exists(folder)
        ? [.. new DirectoryInfo(folder).EnumerateDirectories().SelectMany(language => language.EnumerateFiles(pattern))]
        : [];

    private void Save(ArticleTitle article, ArticleText text) =>
        Save(PathOf(article, TextExtension), new SavedArticle(article.Title, clock.Now, text));

    private void Save(string path, SavedArticle article)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var part = path + HalfWritten;
        lock (files)
        {
            File.WriteAllText(part, JsonSerializer.Serialize(article));
            File.Move(part, path, overwrite: true);
        }
    }

    private string PathOf(ArticleTitle article, string extension) =>
        Path.Combine(folder, article.Language, string.Join('_', article.Title.Split(Path.GetInvalidFileNameChars())) + extension);

    // ----- Wikipedia
    public IReadOnlyDictionary<ArticleTitle, ArticleText> FetchIntroductions(string language, IReadOnlyList<string> titles)
    {
        var answer = Ask(language, $"{PlainText}&exintro=1&exlimit={MostIntroductions}", titles);
        var pages = answer["query"]!["pages"]!.AsArray().ToDictionary(page => (string)page!["title"]!, page => page!);
        var hasMoreToCome = answer["continue"] is not null;
        var texts = new Dictionary<ArticleTitle, ArticleText>();
        foreach (var title in titles)
        {
            var introduction = (string?)pages.GetValueOrDefault(TitleInAnswer(answer, title))?["extract"];
            if (introduction is null && hasMoreToCome)
            {
                continue;                                            // did not fit in this answer: asked again next time
            }

            var article = new ArticleTitle(language, title);
            texts[article] = ArticleText.OfIntroduction(introduction ?? "");
            Save(article, texts[article]);
        }

        return texts;
    }

    public ArticleText FetchWithHistory(ArticleTitle article)
    {
        var text = ArticleText.OfWholeArticle(FetchPlainText(article), article.Language);
        Save(article, text);
        return text;
    }

    public IReadOnlyList<ArticleSection> FetchEverySection(ArticleTitle article) => ArticleSection.AllIn(FetchPlainText(article));

    private string FetchPlainText(ArticleTitle article) =>
        (string?)FirstPage(Ask(article.Language, $"{PlainText}&exlimit=1", [article.Title]))["extract"] ?? "";

    public ArticlePicture? Picture(ArticleTitle article)
    {
        if (Saved(article, PictureExtension) is { } saved)
        {
            return saved.Picture;
        }

        var picture = FetchPicture(article);
        Save(PathOf(article, PictureExtension), new SavedArticle(article.Title, clock.Now, Text: null, picture));
        return picture;
    }

    private ArticlePicture? FetchPicture(ArticleTitle article)
    {
        var file = (string?)FirstPage(Ask(article.Language, "prop=pageimages&piprop=name&pilicense=free", [article.Title]))["pageimage"];
        if (file is null)
        {
            return null;
        }

        var about = FirstPage(Ask(article.Language, $"prop=imageinfo&iiprop=url|extmetadata&iiurlwidth={PictureWidth}", ["File:" + file]))["imageinfo"]?[0];
        return PictureCredit.Of(about?["extmetadata"]) is { } credit && FetchImage((string)about!["thumburl"]!) is { } image
            ? new ArticlePicture(image, credit)
            : null;
    }

    /// <summary>As a data address; null when it is not a picture that the panel can show.</summary>
    private string? FetchImage(string url) => Get(url, content =>
    {
        var type = content.Headers.ContentType?.MediaType;
        using var bytes = new MemoryStream();
        content.ReadAsStream().CopyTo(bytes);
        return PictureTypes.Contains(type) && bytes.Length <= MostPictureBytes ? $"data:{type};base64,{Convert.ToBase64String(bytes.ToArray())}" : null;
    });

    private static JsonNode FirstPage(JsonNode answer) => answer["query"]!["pages"]![0]!;

    /// <summary>Wikipedia answers with the title it ended up at: "Domkerk" is sent on to "St. Martin's Cathedral, Utrecht".</summary>
    private static string TitleInAnswer(JsonNode answer, string title)
    {
        foreach (var kind in new[] { "normalized", "redirects" })
        {
            var sentOn = answer["query"]![kind]?.AsArray().FirstOrDefault(entry => (string?)entry!["from"] == title);
            title = (string?)sentOn?["to"] ?? title;
        }

        return title;
    }

    private JsonNode Ask(string language, string question, IReadOnlyList<string> titles)
    {
        var url = $"https://{language}.wikipedia.org/w/api.php?action=query&format=json&formatversion=2&redirects=1&{question}"
            + $"&titles={Uri.EscapeDataString(string.Join('|', titles))}";
        var started = Stopwatch.StartNew();
        var answer = Get(url, content => JsonNode.Parse(content.ReadAsStream())!);
        log?.Detail(string.Create(
            CultureInfo.InvariantCulture, $"Wikipedia ({language}) answered in {started.Elapsed.TotalSeconds:F1} s about: {string.Join(", ", titles)}"));
        return answer;
    }

    private T Get<T>(string url, Func<HttpContent, T> read)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = http.Send(request);
            if (!response.IsSuccessStatusCode)
            {
                throw new ArticlesNotAvailableException($"Wikipedia answered {(int)response.StatusCode}", WaitAskedBy(response));
            }

            return read(response.Content);
        }
        catch (Exception problem) when (problem is HttpRequestException or TaskCanceledException or IOException)
        {
            throw new ArticlesNotAvailableException($"Wikipedia cannot be reached ({problem.Message})");
        }
    }

    private TimeSpan? WaitAskedBy(HttpResponseMessage response) =>
        response.Headers.RetryAfter is { } wait ? wait.Delta ?? wait.Date - clock.Now : null;

    /// <summary>What is in a file: the text, or in a file of its own the picture. A picture file without a picture: the article has none to show.</summary>
    private sealed record SavedArticle(string Title, DateTimeOffset FetchedAt, ArticleText? Text, ArticlePicture? Picture = null);
}
