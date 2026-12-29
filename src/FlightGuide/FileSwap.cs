namespace FlightGuide;

/// <summary>Puts a finished new file in place of the old one.</summary>
internal static class FileSwap
{
    private const int Tries = 100;
    private const int PauseMs = 100;

    /// <summary>A lookup may have the old file open for a moment (Windows will not replace an open file), so this tries again for a few seconds.</summary>
    public static void Replace(string newFile, string target)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(newFile, target, overwrite: true);
                return;
            }
            catch (Exception inUse) when (attempt < Tries - 1 && inUse is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(PauseMs);
            }
        }
    }
}
