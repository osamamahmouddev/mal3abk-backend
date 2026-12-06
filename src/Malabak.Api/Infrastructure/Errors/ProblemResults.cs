using System.Globalization;
using Malabak.SharedKernel;

namespace Malabak.Api.Infrastructure.Errors;

/// <summary>Problem responses that tell a rate-limited caller when to try again.</summary>
public static class ProblemResults
{
    /// <summary>
    /// A problem for <paramref name="error"/>. When the error carries a wait (a locked sign-in, an OTP cooldown), the
    /// response also has a Retry-After header and a <c>retryAfterSeconds</c> field so the page can count down.
    /// </summary>
    public static IResult For(Error error, int statusCode)
    {
        if (error.RetryAfter is not { } wait)
        {
            return Results.Problem(title: error.Code, detail: error.Description, statusCode: statusCode);
        }

        var seconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
        return new RetryAfterResult(
            Results.Problem(
                title: error.Code,
                detail: error.Description,
                statusCode: statusCode,
                extensions: new Dictionary<string, object?> { ["retryAfterSeconds"] = seconds }),
            seconds);
    }

    private sealed class RetryAfterResult(IResult inner, int seconds) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            return inner.ExecuteAsync(httpContext);
        }
    }
}
