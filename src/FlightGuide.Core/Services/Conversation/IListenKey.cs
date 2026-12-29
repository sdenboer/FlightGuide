namespace FlightGuide.Core.Services.Conversation;

/// <summary>What the push-to-talk key does in API mode: record while it is held, then the guide answers.</summary>
public interface IListenKey
{
    /// <summary>Should the key record for the guide right now? Not while the guide is still loading or when API mode is off.</summary>
    bool IsListening();

    /// <summary>The key went down: the guide stops talking and the recording starts.</summary>
    void Press();

    /// <summary>The key came up: the recording goes to the guide.</summary>
    void Release();
}
