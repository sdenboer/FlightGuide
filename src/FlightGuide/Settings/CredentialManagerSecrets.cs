using System.Runtime.InteropServices;
using System.Text;
using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Settings;

/// <summary>
/// The API keys in Windows Credential Manager, each under its name and "FlightGuide".
/// </summary>
internal sealed class CredentialManagerSecrets : ISecretStore
{
    private const string Service = "FlightGuide";
    private const uint GenericCredential = 1;
    private const uint PersistForThisUser = 2;

    public string Load(string name) => Read(TargetOf(name)) ?? "";

    public void Save(string name, string value)
    {
        var target = TargetOf(name);
        if (value.Length == 0)
        {
            CredDelete(target, GenericCredential, 0);
            return;
        }

        var secret = Encoding.Unicode.GetBytes(value);
        var credential = new Credential
        {
            Type = GenericCredential,
            TargetName = target,
            UserName = name,
            CredentialBlobSize = (uint)secret.Length,
            CredentialBlob = Marshal.AllocHGlobal(secret.Length),
            Persist = PersistForThisUser,
        };
        try
        {
            Marshal.Copy(secret, 0, credential.CredentialBlob, secret.Length);
            if (!CredWrite(ref credential, 0))
            {
                throw new InvalidOperationException($"Windows Credential Manager would not store the key (error {Marshal.GetLastWin32Error()}).");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(credential.CredentialBlob);
        }
    }

    private static string TargetOf(string name) => $"{name}@{Service}";

    private static string? Read(string target)
    {
        if (!CredRead(target, GenericCredential, 0, out var found))
        {
            return null;
        }

        try
        {
            var credential = Marshal.PtrToStructure<Credential>(found);
            var secret = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, secret, 0, secret.Length);
            return Encoding.Unicode.GetString(secret);
        }
        finally
        {
            CredFree(found);
        }
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out nint credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(nint buffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public nint CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public nint Attributes;
        public string? TargetAlias;
        public string UserName;
    }
}
