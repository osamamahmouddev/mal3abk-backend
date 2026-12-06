using System.Text.Json;
using FluentAssertions;
using Malabak.Api.Infrastructure.Errors;
using Malabak.Modules.Identity.Application.PasswordAuth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>A locked sign-in tells the page how long is left, in the Retry-After header and the body.</summary>
public sealed class ProblemResultsTests
{
    private static async Task<(HttpContext Http, JsonElement Body)> RunAsync(IResult result)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        await result.ExecuteAsync(http);
        http.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(http.Response.Body);
        return (http, doc.RootElement.Clone());
    }

    [Fact]
    public async Task ALockedSignIn_SaysWhenToTryAgainAsync()
    {
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        var error = PasswordAuthErrors.ThrottledUntil(now.AddSeconds(271.2), now);

        var (http, body) = await RunAsync(ProblemResults.For(error, StatusCodes.Status429TooManyRequests));

        http.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        http.Response.Headers.RetryAfter.ToString().Should().Be("272", "rounded up so the page never lets a try in early");
        body.GetProperty("title").GetString().Should().Be("Identity.LoginThrottled");
        body.GetProperty("retryAfterSeconds").GetInt32().Should().Be(272);
    }

    [Fact]
    public async Task AnErrorWithoutAWait_IsAPlainProblemAsync()
    {
        var (http, body) = await RunAsync(ProblemResults.For(PasswordAuthErrors.InvalidCredentials, StatusCodes.Status401Unauthorized));

        http.Response.Headers.ContainsKey("Retry-After").Should().BeFalse();
        body.TryGetProperty("retryAfterSeconds", out _).Should().BeFalse();
        PasswordAuthErrors.ThrottledUntil(null, DateTime.UtcNow).RetryAfter.Should().BeNull();
    }
}
