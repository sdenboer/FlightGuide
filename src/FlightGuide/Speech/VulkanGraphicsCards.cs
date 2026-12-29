using System.Runtime.InteropServices;
using System.Text;

namespace FlightGuide.Speech;

/// <summary>The graphics cards as Whisper's own Vulkan library sees them. The place in the list is the number Whisper knows the card by.</summary>
internal static class VulkanGraphicsCards
{
    private const string Library = @"runtimes\vulkan\win-x64\ggml-vulkan-whisper.dll";
    private const int LongestName = 256;

    // Read once: the library must not be started by two threads at the same time.
    private static readonly Lazy<IReadOnlyList<string>> Found = new(Read);

    /// <summary>Empty when this PC has no Vulkan driver.</summary>
    public static IReadOnlyList<string> Names => Found.Value;

    private static List<string> Read()
    {
        try
        {
            // Without a usable driver this gives nothing, where asking for the cards straight away would stop FlightGuide.
            return ggml_backend_vk_reg() == IntPtr.Zero ? [] : [.. Enumerable.Range(0, ggml_backend_vk_get_device_count()).Select(NameOf)];
        }
        catch (DllNotFoundException)
        {
            return [];
        }
    }

    private static string NameOf(int card)
    {
        var name = new byte[LongestName];
        ggml_backend_vk_get_device_description(card, name, (nuint)name.Length);
        return Encoding.UTF8.GetString(name, 0, Array.IndexOf(name, (byte)0));
    }

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ggml_backend_vk_reg();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int ggml_backend_vk_get_device_count();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern void ggml_backend_vk_get_device_description(int card, byte[] name, nuint size);
}
