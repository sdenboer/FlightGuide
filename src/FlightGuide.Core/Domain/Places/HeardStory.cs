namespace FlightGuide.Core.Domain.Places;

/// <summary>A story from the area that you heard to the end: what the article told about this topic.</summary>
public sealed record HeardStory(ArticleTitle Article, string Topic);
