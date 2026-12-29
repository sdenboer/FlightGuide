namespace FlightGuide.Updates;

/// <summary>
/// Puts a new version in place of this one. Windows does not let a program delete or overwrite its own files while it runs, but it does let
/// it move them, so no other program is needed for this.
/// </summary>
internal static class ProgramFiles
{
    /// <summary>
    /// File by file, because a folder with a library that is in use cannot be moved. Only files the new version also has are replaced, so the
    /// data folder stays. When it fails, everything is put back.
    /// </summary>
    /// <param name="oldFiles">Where the replaced files go. They are in use until this program has stopped.</param>
    public static void Replace(string program, string newProgram, string oldFiles)
    {
        var moved = new Stack<(string From, string To)>();
        void Move(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(from, to);
            moved.Push((from, to));
        }

        try
        {
            foreach (var newFile in Directory.GetFiles(newProgram, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(newProgram, newFile);
                var target = Path.Combine(program, name);
                if (File.Exists(target))
                {
                    Move(target, Path.Combine(oldFiles, name));
                }

                Move(newFile, target);
            }
        }
        catch
        {
            while (moved.TryPop(out var move))
            {
                File.Move(move.To, move.From);
            }

            throw;
        }
    }
}
