namespace FlightGuide.Desktop;

/// <summary>Tells why FlightGuide stopped: in a message box, or only in the console when it runs without a window.</summary>
internal sealed class ProblemMessage(bool hasWindow)
{
    /// <summary>Where the whole error goes. Null as long as the folder is not known.</summary>
    public string? ErrorFile { get; set; }

    public void Show(string advice) => Tell(advice);

    /// <summary>For an error nobody expected: with its place in the code in a file.</summary>
    public void ShowError(string error, string wholeError)
    {
        var savedIn = Save(wholeError) ? $"\n\nThe details are in {ErrorFile}" : "";
        Tell($"FlightGuide stopped because of an error:\n{error}{savedIn}");
    }

    private void Tell(string text)
    {
        Console.Error.WriteLine(text);
        if (hasWindow)
        {
            MessageBox.Show(text, "FlightGuide", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool Save(string wholeError)
    {
        if (ErrorFile is null)
        {
            return false;
        }

        try
        {
            File.WriteAllText(ErrorFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {wholeError}{Environment.NewLine}");
            return true;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return false;                                    // the message itself still tells what went wrong
        }
    }
}
