namespace FlightGuide.Core.Domain.Data;

/// <summary>The Wikipedia articles on the disk. The bytes are of the texts and the pictures.</summary>
public sealed record SavedArticles(int Count, long Bytes);
