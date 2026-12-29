using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Community;

/// <summary>The add-ons as they come with this FlightGuide: they are part of the exe.</summary>
internal static class AddonsInTheExe
{
    /// <summary>Each file by its path inside the folder of the add-on.</summary>
    public static IReadOnlyDictionary<string, byte[]> FilesOf(ToolbarAddon addon)
    {
        var folder = $"toolbar-addons\\{addon.Folder}\\";
        return typeof(AddonsInTheExe).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(folder, StringComparison.Ordinal))
            .ToDictionary(name => name[folder.Length..], Read, StringComparer.OrdinalIgnoreCase);
    }

    private static byte[] Read(string name)
    {
        using var file = typeof(AddonsInTheExe).Assembly.GetManifestResourceStream(name)!;
        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        return bytes.ToArray();
    }
}
