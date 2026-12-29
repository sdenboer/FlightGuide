using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Core.Services.Conversation;

/// <summary>What the guide is telling about, for "tell me more".</summary>
/// <param name="Places">The places whose texts the AI got for it.</param>
/// <param name="Messages">How many of the last messages in the conversation are about it.</param>
/// <param name="IsCertain">FlightGuide or the pilot chose the places, not the AI.</param>
public sealed record Topic(IReadOnlyList<ListedPlace> Places, int Messages, bool IsCertain);
