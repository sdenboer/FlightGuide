using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Tests.Fakes;

internal sealed class FakeInstructions : IInstructions
{
    public const string TemplateText = "Always.\nMy name is {pilot}.\n[desktop] Call the guide_book tool.\n[api] The guide book comes with each message.\n[api] A message with [Point out] is not from me.\nAlso always.\n[sassy] Sharp.\n";

    string IInstructions.Template() => TemplateText;

    public string ForSelectedPlace() => "Tell me about this place only, in {sentences} sentences.";
}
