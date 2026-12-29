namespace FlightGuide.Data;

/// <summary>Another size or time: the map was built again or replaced.</summary>
internal readonly record struct MapFileVersion(DateTime ChangedAt, long Size)
{
    public static MapFileVersion Of(string path)
    {
        var file = new FileInfo(path);
        return new MapFileVersion(file.LastWriteTimeUtc, file.Length);
    }
}
