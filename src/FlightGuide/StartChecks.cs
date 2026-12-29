namespace FlightGuide;

/// <summary>What must be right before FlightGuide can start. Each check throws a <see cref="CannotStartException"/>.</summary>
internal static class StartChecks
{
    /// <summary>When you start the exe inside a zip, Windows only unpacks the exe itself, without the folders beside it.</summary>
    public static void IsUnzipped(string folderBesideTheExe)
    {
        if (!Directory.Exists(folderBesideTheExe))
        {
            throw new CannotStartException("Unzip the whole folder first, and start FlightGuide.exe from there.");
        }
    }

    /// <summary>Makes the data folder too: a new copy of FlightGuide has none.</summary>
    public static void CanWrite(AppFolders folders)
    {
        try
        {
            Directory.CreateDirectory(folders.Writable(folders.Data));
            using var file = new FileStream(
                folders.Writable(folders.Data, "write-check.tmp"), FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new CannotStartException(
                $"FlightGuide cannot save anything in its own folder:\n{folders.Root}\n\nMove the folder to a place such as C:\\FlightGuide.", problem);
        }
    }

    /// <summary>Holds the name of the running app. Dispose it when the app stops.</summary>
    public static Mutex IsTheOnlyOne(string name)
    {
        var running = new Mutex(initiallyOwned: false, name, out var isNew);
        if (!isNew)
        {
            running.Dispose();
            throw new CannotStartException("FlightGuide is already running. Look for its icon in the taskbar, near the clock.");
        }

        return running;
    }
}
