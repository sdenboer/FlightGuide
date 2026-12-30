using FlightGuide.ClaudeTools.App;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Ports.In;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.App;
using FlightGuide.Core.Services.Logging;
using FlightGuide.Tests.Fakes;
using FlightGuide.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace FlightGuide.Tests.ClaudeTools;

/// <summary>The tools program and the app's tool routes together, over a real local address.</summary>
public sealed class ToolsOverHttpTests : IAsyncLifetime
{
    private sealed class FakeDesktopTools : IDesktopTools
    {
        public int Hellos { get; private set; }

        public List<(int? Clock, double? Distance)> Looks { get; } = [];

        public List<string> Finds { get; } = [];

        public bool Breaks { get; set; }

        public void ToolsStarted() => Hellos++;

        public GuideBook GuideBook() => Breaks
            ? throw new InvalidOperationException("no map")
            : new GuideBook { Status = "ok", Updated = "12:00:00", Lat = 52.09 };

        public PlaceAnswer Look(int? clock, double? distanceNm)
        {
            Looks.Add((clock, distanceNm));
            return new PlaceAnswer([new ToolPlace("A12", "highway", 1.0, 2, "ahead on the right", null, null)], null);
        }

        public PlaceAnswer Find(string name)
        {
            Finds.Add(name);
            return new PlaceAnswer([], "nothing");
        }
    }

    private sealed class FakeInstructions : IInstructions
    {
        public string Template() => "You are my tour guide.\n";

        public string ForSelectedPlace() => throw new NotSupportedException();
    }

    private readonly FakeDesktopTools tools = new();
    private WebApplication? server;
    private int port;

    public async Task InitializeAsync()
    {
        port = LocalPort.Free();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        server = builder.Build();
        var setup = new ClaudeDesktopSetup(new FakeInstructions(), "C:\\FlightGuide.ClaudeTools.exe");
        ToolEndpoints.Map(server, tools, setup, new ActivityLog(new FakeClock(), new ListLogWriter()));
        await server.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [Fact]
    public void The_guide_book_comes_back_as_the_json_of_the_page()
    {
        var answer = new AppOverHttp(port).Get(ToolRoutes.GuideBook);

        Assert.Contains("\"status\":\"ok\"", answer);
        Assert.Contains("\"lat\":52.09", answer);
    }

    [Fact]
    public void Instructions_come_back_as_text()
    {
        var answer = new AppOverHttp(port).Get(ToolRoutes.Instructions);

        Assert.Equal("You are my tour guide.\n", answer);
    }

    [Fact]
    public void Look_and_find_get_their_arguments()
    {
        var app = new AppOverHttp(port);

        app.Get(ToolRoutes.Look + "?clock=2&distance_nm=1.5");
        var found = app.Get(ToolRoutes.Find + "?name=Sint%20Jans%20%26%20Zoon");

        Assert.Equal((2, 1.5), tools.Looks.Single());
        Assert.Equal(["Sint Jans & Zoon"], tools.Finds);
        Assert.Contains("nothing", found);
    }

    [Fact]
    public void Saying_hello_reaches_the_app_once_before_the_first_question()
    {
        var app = new AppOverHttp(port);

        app.Get(ToolRoutes.GuideBook);
        app.Get(ToolRoutes.GuideBook);

        Assert.Equal(1, tools.Hellos);
    }

    [Fact]
    public void A_failure_in_the_app_comes_back_in_words()
    {
        tools.Breaks = true;

        var problem = Assert.Throws<AppFailedException>(() => new AppOverHttp(port).Get(ToolRoutes.GuideBook));

        Assert.Equal("InvalidOperationException: no map", problem.Message);
    }

    [Fact]
    public void Nothing_listening_means_flightguide_is_not_running()
    {
        Assert.Throws<AppNotRunningException>(() => new AppOverHttp(LocalPort.Free()).Get(ToolRoutes.GuideBook));
    }
}
