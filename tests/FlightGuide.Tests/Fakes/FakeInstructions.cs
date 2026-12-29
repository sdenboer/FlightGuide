using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeInstructions : IInstructions
{
    public const string TemplateText = "Always.\n[desktop] Call the notes tool.\n[api] Notes come with each message.\n[api] A message with [Point out] is not from me.\nAlso always.\n";

    string IInstructions.Template() => TemplateText;

    public string ForSelectedPlace() => "Tell me about this place only, in {sentences} sentences.";
}
