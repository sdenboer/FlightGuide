using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Files;

/// <summary>
/// The text files beside this class, which are part of the exe. instructions.txt has the guide's instructions for both modes. After it
/// comes api_instructions.txt: lines only this app's API mode needs, each added as an "[api] " line. What the button on a selected
/// place asks is in selected_place.txt.
/// </summary>
internal sealed class InstructionsInTheExe : IInstructions
{
    private const string ApiMarker = "[api] ";

    public string Template()
    {
        var apiLines = Read("api_instructions.txt").Split('\n');
        return Read("instructions.txt") + "\n" + string.Concat(apiLines.Select(line => ApiMarker + line + "\n"));
    }

    public string ForSelectedPlace() => Read("selected_place.txt");

    private static string Read(string name)
    {
        using var file = typeof(InstructionsInTheExe).Assembly.GetManifestResourceStream($"FlightGuide.Files.{name}")!;
        using var reader = new StreamReader(file);
        return reader.ReadToEnd().ReplaceLineEndings("\n").Trim('\n');
    }
}
