namespace FlightGuide;

/// <summary>Deletes a folder that was in use a moment ago.</summary>
internal static class FolderRemoval
{
    private const int Tries = 100;
    private const int PauseMs = 100;

    /// <summary>After an update the old version is still stopping when the new one starts, so this tries again for some seconds. False: something is still there.</summary>
    /// <param name="tries">Only a test has another number.</param>
    public static bool Delete(string folder, int tries = Tries)
    {
        for (var attempt = 1; Directory.Exists(folder); attempt++)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception inUse) when (inUse is IOException or UnauthorizedAccessException)
            {
                if (attempt == tries)
                {
                    return false;
                }

                Thread.Sleep(PauseMs);
            }
        }

        return true;
    }
}
