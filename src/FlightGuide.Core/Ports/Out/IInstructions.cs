namespace FlightGuide.Core.Ports.Out;

/// <summary>The guide's instructions: the template of both modes, and the question about a selected place.</summary>
public interface IInstructions
{
    string Template();

    /// <summary>What the guide is asked about a place the pilot selected on the page; {sentences} is how long the answer may be.</summary>
    string ForSelectedPlace();
}
