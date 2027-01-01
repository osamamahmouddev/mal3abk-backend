namespace Malabak.Api.Endpoints;

/// <summary>
/// Lets team and squad-promo links on <c>https://mal3abk.runasp.net</c> open the app directly (Android App Links / iOS
/// Universal Links). A user without the app sees the corresponding public landing page. The staging host deliberately
/// does not associate with the production app, so its landing page can launch the staging flavor by custom scheme.
/// </summary>
public static class DeepLinkEndpoints
{
    public static void MapDeepLinkEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/.well-known/assetlinks.json", (HttpRequest request) =>
        {
            if (IsStagingHost(request.Host.Host)) return Results.Json(Array.Empty<object>());

            return Results.Json(new object[]
            {
                new
                {
                    relation = new[] { "delegate_permission/common.handle_all_urls" },
                    target = new
                    {
                        @namespace = "android_app",
                        package_name = "com.malabak.app",
                        sha256_cert_fingerprints = new[]
                        {
                            "54:73:0D:DC:94:FD:22:2D:8D:31:99:89:56:59:F7:A3:4D:E4:AD:C8:53:1B:8F:EC:D7:DD:C7:DE:02:C7:FA:36"
                        }
                    }
                }
            });
        }).AllowAnonymous();

        app.MapGet("/.well-known/apple-app-site-association", (HttpRequest request) =>
        {
            if (IsStagingHost(request.Host.Host))
            {
                return Results.Json(new
                {
                    applinks = new
                    {
                        apps = Array.Empty<string>(),
                        details = Array.Empty<object>()
                    }
                }, contentType: "application/json");
            }

            return Results.Json(new
            {
                applinks = new
                {
                    apps = Array.Empty<string>(),
                    details = new[]
                    {
                        new
                        {
                            appID = "SJA3535YVT.com.malabak.app",
                            paths = new[] { "/join/*", "/squad-promo/*" }
                        }
                    }
                }
            }, contentType: "application/json");
        }).AllowAnonymous();
    }

    private static bool IsStagingHost(string host) =>
        host.StartsWith("mal3abk-staging.", StringComparison.OrdinalIgnoreCase);
}
