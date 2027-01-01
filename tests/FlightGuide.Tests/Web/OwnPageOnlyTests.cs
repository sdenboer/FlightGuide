using FlightGuide.Core.Services.Logging;
using System.Net;
using FlightGuide.Tests.Fakes;
using FlightGuide.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FlightGuide.Tests.Web;

/// <summary>Who may send commands to the app, over a real local address. "own" stands for the address of the app itself.</summary>
public sealed class OwnPageOnlyTests : IAsyncLifetime
{
    private const string Own = "own";

    private readonly HttpClient browser = new();
    private WebApplication? server;
    private Uri address = new("http://127.0.0.1");
    private int commands;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        server = builder.Build();
        server.Use(OwnPageOnly.RefuseOthers(new ActivityLog(new FakeClock(), new ListLogWriter())));
        server.MapPost("/command", () => { commands++; return Results.Ok(); });
        server.MapGet("/picture", () => Results.Ok());
        await server.StartAsync();
        address = new Uri(server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
    }

    public async Task DisposeAsync()
    {
        browser.Dispose();
        await server!.DisposeAsync();
    }

    [Theory]
    [InlineData("127.0.0.1", Own)]
    [InlineData("localhost", Own)]
    [InlineData("127.0.0.1", null)]
    public async Task The_own_page_and_programs_are_let_in(string host, string? origin)
    {
        Assert.Equal(HttpStatusCode.OK, await SendAsync(host, origin));
        Assert.Equal(1, commands);
    }

    [Theory]
    [InlineData("127.0.0.1", "https://example.com")]
    [InlineData("127.0.0.1", "http://127.0.0.1:3000")]
    [InlineData("127.0.0.1", "null")]
    [InlineData("example.com", Own)]
    [InlineData("example.com", null)]
    public async Task Other_websites_are_refused_and_nothing_happens(string host, string? origin)
    {
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(host, origin));
        Assert.Equal(0, commands);
    }

    [Theory]
    [InlineData("cross-site", "no-cors", HttpStatusCode.Forbidden)]
    [InlineData("same-site", "no-cors", HttpStatusCode.Forbidden)]
    [InlineData("same-origin", "no-cors", HttpStatusCode.OK)]
    [InlineData("cross-site", "navigate", HttpStatusCode.OK)]
    public async Task A_picture_on_another_website_is_refused_and_a_link_to_flightguide_works(string site, string mode, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, "/picture"));
        request.Headers.Add("Sec-Fetch-Site", site);
        request.Headers.Add("Sec-Fetch-Mode", mode);

        using var answer = await browser.SendAsync(request);

        Assert.Equal(expected, answer.StatusCode);
    }

    private async Task<HttpStatusCode> SendAsync(string host, string? origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "/command"));
        request.Headers.Host = $"{host}:{address.Port}";
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin == Own ? $"http://{host}:{address.Port}" : origin);
        }

        using var answer = await browser.SendAsync(request);
        return answer.StatusCode;
    }
}
