namespace FlightGuide.Core.Services.Conversation;

/// <summary>
/// What the guide book and the Wikipedia texts are called in what the AI gets. A small model that reads "guide book" or "facts" talks about
/// its guide book and its notes. The normal guide therefore gets them as what it sees and what it knows. The sassy guide keeps the old
/// names: it never talks about them, and its remarks depend on the exact words.
/// </summary>
internal static class SourceNames
{
    private const string WhatYouSee = "[What you see]";
    private const string WhatYouKnow = "[What you know]";

    public static string For(string text, bool isSassy) => isSassy ? text : text
        .Replace("[Guide book]", WhatYouSee, StringComparison.Ordinal)
        .Replace("[Facts]", WhatYouKnow, StringComparison.Ordinal)
        .Replace("the guide book", WhatYouSee, StringComparison.OrdinalIgnoreCase)
        .Replace("your guide book", WhatYouSee, StringComparison.OrdinalIgnoreCase)
        .Replace("guide book", WhatYouSee, StringComparison.OrdinalIgnoreCase);
}
