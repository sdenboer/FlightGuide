namespace FlightGuide.Core.Ports.Out;

/// <summary>The API keys (of the AIs and Serper), kept encrypted by Windows, never in a file.</summary>
public interface ISecretStore
{
    /// <summary>The stored key, or empty when there is none.</summary>
    string Load(string name);

    /// <summary>Stores a key; an empty value removes it.</summary>
    void Save(string name, string value);
}
