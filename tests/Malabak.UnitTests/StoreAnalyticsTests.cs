using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Malabak.Api.Infrastructure.Marketing;
using Malabak.SharedKernel.Time;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Malabak.UnitTests;

public sealed class StoreAnalyticsTests
{
    private readonly FakeClock _clock = new(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task AppStoreSummaryCountsOnlyTheConfiguredAppsDownloadUnitsAsync()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key = ecdsa.ExportECPrivateKeyPem();
        var report = Gzip(
            "Provider\tProvider Country\tSKU\tDeveloper\tTitle\tVersion\tProduct Type Identifier\tUnits\n" +
            "APPLE\tUS\tcom.malabak.app\tMalabak\tMalabak\t1.0\t1\t42\n" +
            "APPLE\tUS\tcom.malabak.app\tMalabak\tMalabak\t1.0\t7\t8\n" +
            "APPLE\tUS\tanother.app\tOther\tOther\t1.0\t1\t10\n");
        var handler = new SalesReportHandler(report);
        using var http = new HttpClient(handler);
        var service = CreateService(http, new StoreAnalyticsOptions
        {
            AppStoreIssuerId = "issuer-id",
            AppStoreKeyId = "key-id",
            AppStorePrivateKeyP8 = key,
            AppStoreVendorNumber = "95293886",
            AppStoreSku = "com.malabak.app"
        });

        var summary = await service.GetSummaryAsync(1);

        summary.Ios.Configured.Should().BeTrue();
        summary.Ios.Available.Should().BeTrue();
        summary.Ios.TotalDownloads.Should().Be(42);
        summary.Ios.PeriodDownloads.Should().Be(42);
        summary.Ios.Daily.Should().ContainSingle().Which.Downloads.Should().Be(42);

        var request = handler.Request ?? throw new InvalidOperationException("The App Store request was not sent.");
        request.RequestUri!.ToString().Should().Contain("filter%5BreportType%5D=SALES");
        request.RequestUri.ToString().Should().Contain("filter%5BvendorNumber%5D=95293886");

        var token = request.Headers.Authorization!.Parameter!;
        var tokenParts = token.Split('.');
        tokenParts.Should().HaveCount(3);
        using var header = JsonDocument.Parse(FromBase64Url(tokenParts[0]));
        header.RootElement.GetProperty("alg").GetString().Should().Be("ES256");
        header.RootElement.GetProperty("kid").GetString().Should().Be("key-id");
        using var claims = JsonDocument.Parse(FromBase64Url(tokenParts[1]));
        claims.RootElement.GetProperty("iss").GetString().Should().Be("issuer-id");
        claims.RootElement.GetProperty("aud").GetString().Should().Be("appstoreconnect-v1");
        ecdsa.VerifyData(
                Encoding.UTF8.GetBytes($"{tokenParts[0]}.{tokenParts[1]}"),
                FromBase64Url(tokenParts[2]),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task AppStoreSummaryRemainsUnavailableWhenCredentialsAreNotConfiguredAsync()
    {
        var handler = new SalesReportHandler([]);
        using var http = new HttpClient(handler);
        var service = CreateService(http, new StoreAnalyticsOptions());

        var summary = await service.GetSummaryAsync(1);

        summary.Ios.Configured.Should().BeFalse();
        summary.Ios.Available.Should().BeFalse();
        summary.Ios.StatusMessage.Should().NotBeNullOrWhiteSpace();
        handler.Request.Should().BeNull();
    }

    private StoreAnalyticsService CreateService(HttpClient http, StoreAnalyticsOptions options) =>
        new(
            http,
            Options.Create(options),
            new MemoryCache(new MemoryCacheOptions()),
            _clock,
            NullLogger<StoreAnalyticsService>.Instance);

    private static byte[] Gzip(string contents)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionMode.Compress, leaveOpen: true))
        using (var writer = new StreamWriter(gzip, Encoding.UTF8))
        {
            writer.Write(contents);
        }

        return output.ToArray();
    }

    private static byte[] FromBase64Url(string value)
    {
        var normalized = value.Replace('-', '+').Replace('_', '/');
        normalized += new string('=', (4 - normalized.Length % 4) % 4);
        return Convert.FromBase64String(normalized);
    }

    private sealed class SalesReportHandler(byte[] report) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(report)
            });
        }
    }
}
