using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Malabak.SharedKernel;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Malabak.Api.Infrastructure.Marketing;

public sealed class StoreAnalyticsOptions
{
    public const string SectionName = "StoreAnalytics";

    public string? GooglePlayClientEmail { get; set; }
    public string? GooglePlayPrivateKeyPem { get; set; }
    public string GooglePlayBucketName { get; set; } = "pubsite_prod_5709264513282781342";
    public string GooglePlayPackageName { get; set; } = "com.malabak.app";

    // App Store Connect API
    public string? AppStoreIssuerId { get; set; }
    public string? AppStoreKeyId { get; set; }
    public string? AppStorePrivateKeyP8 { get; set; }
    public string? AppStorePrivateKeyPath { get; set; }
    public string? AppStoreVendorNumber { get; set; }
    public string? AppStoreSku { get; set; }
}

public sealed record StoreDayMetric(string Date, int Downloads, int ActiveDevices, int Uninstalls);

public sealed record StorePlatformDto(
    string Platform,
    bool Configured,
    bool Available,
    string? StatusMessage,
    int TotalDownloads,
    int PeriodDownloads,
    int ActiveDevices,
    IReadOnlyList<StoreDayMetric> Daily);

public sealed record StoreAnalyticsDto(
    int Days,
    DateTime GeneratedAtUtc,
    int TotalDownloads,
    int PeriodDownloads,
    int ActiveDevices,
    StorePlatformDto Android,
    StorePlatformDto Ios);

/// <summary>
/// Fetches app download & active-device statistics from Google Play Cloud Storage reports (and App Store Connect when configured).
/// Credentials are supplied via secret configuration or a private key file and are never logged.
/// </summary>
public sealed class StoreAnalyticsService
{
    private const string _cacheKeyPrefix = "admin:store-analytics:";
    private static readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(30);

    private readonly HttpClient _http;
    private readonly StoreAnalyticsOptions _options;
    private readonly IMemoryCache _cache;
    private readonly IClock _clock;
    private readonly ILogger<StoreAnalyticsService> _logger;

    public StoreAnalyticsService(
        HttpClient http,
        IOptions<StoreAnalyticsOptions> options,
        IMemoryCache cache,
        IClock clock,
        ILogger<StoreAnalyticsService> logger)
    {
        _http = http;
        _options = options.Value;
        _cache = cache;
        _clock = clock;
        _logger = logger;
    }

    public async Task<StoreAnalyticsDto> GetSummaryAsync(int days, CancellationToken cancellationToken = default)
    {
        days = Math.Clamp(days, 1, 90);
        var cacheKey = $"{_cacheKeyPrefix}{days}";

        if (_cache.TryGetValue(cacheKey, out StoreAnalyticsDto? cached) && cached is not null)
        {
            return cached;
        }

        var android = await FetchGooglePlayAsync(days, cancellationToken);
        var ios = await FetchAppStoreAsync(days, cancellationToken);

        var dto = new StoreAnalyticsDto(
            Days: days,
            GeneratedAtUtc: _clock.UtcNow,
            TotalDownloads: android.TotalDownloads + ios.TotalDownloads,
            PeriodDownloads: android.PeriodDownloads + ios.PeriodDownloads,
            ActiveDevices: android.ActiveDevices + ios.ActiveDevices,
            Android: android,
            Ios: ios);

        // Cache shorter (2 minutes) when waiting for Google permission propagation, 30 minutes when live data is fetched.
        var ttl = android.Available || ios.Available ? _cacheTtl : TimeSpan.FromMinutes(2);
        _cache.Set(cacheKey, dto, ttl);
        return dto;
    }

    private async Task<StorePlatformDto> FetchGooglePlayAsync(int days, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.GooglePlayClientEmail) ||
            string.IsNullOrWhiteSpace(_options.GooglePlayPrivateKeyPem) ||
            string.IsNullOrWhiteSpace(_options.GooglePlayBucketName))
        {
            return new StorePlatformDto(
                Platform: "Android",
                Configured: false,
                Available: false,
                StatusMessage: "حساب خدمة Google Play غير مضبوط في متغيرات السيرفر.",
                TotalDownloads: 0,
                PeriodDownloads: 0,
                ActiveDevices: 0,
                Daily: []);
        }

        string accessToken;
        try
        {
            accessToken = await AcquireGoogleTokenAsync(
                _options.GooglePlayClientEmail,
                _options.GooglePlayPrivateKeyPem,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to acquire Google OAuth token for Play Store analytics.");
            return new StorePlatformDto(
                Platform: "Android",
                Configured: true,
                Available: false,
                StatusMessage: "تعذر مصادقة حساب Google Service Account.",
                TotalDownloads: 0,
                PeriodDownloads: 0,
                ActiveDevices: 0,
                Daily: []);
        }

        var todayUtc = DateOnly.FromDateTime(_clock.UtcNow);
        var fromDate = todayUtc.AddDays(-(days - 1));
        var months = EnumerateMonths(fromDate, todayUtc);

        var rows = new List<StoreDayMetric>();
        var totalUserInstalls = 0;
        var latestActiveDevices = 0;
        var anyFound = false;
        var permissionDenied = false;

        foreach (var ym in months)
        {
            var objectName = $"stats/installs/installs_{_options.GooglePlayPackageName}_{ym}_overview.csv";
            var url = $"https://storage.googleapis.com/storage/v1/b/{Uri.EscapeDataString(_options.GooglePlayBucketName)}/o/{Uri.EscapeDataString(objectName)}?alt=media";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var resp = await _http.SendAsync(req, cancellationToken);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                continue;
            }

            if (resp.StatusCode == HttpStatusCode.Forbidden)
            {
                permissionDenied = true;
                continue;
            }

            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google Play Storage returned HTTP {Status} for {Object}.", (int)resp.StatusCode, objectName);
                continue;
            }

            anyFound = true;
            var bytes = await resp.Content.ReadAsByteArrayAsync(cancellationToken);
            var text = DecodePlayCsv(bytes);
            ParsePlayInstallsCsv(text, rows, ref totalUserInstalls, ref latestActiveDevices);
        }

        if (!anyFound && permissionDenied)
        {
            return new StorePlatformDto(
                Platform: "Android",
                Configured: true,
                Available: false,
                StatusMessage: "بانتظار تفعيل صلاحية القراءة على Google Cloud Storage Bucket من طرف Google (403).",
                TotalDownloads: 0,
                PeriodDownloads: 0,
                ActiveDevices: 0,
                Daily: []);
        }

        if (!anyFound)
        {
            return new StorePlatformDto(
                Platform: "Android",
                Configured: true,
                Available: false,
                StatusMessage: "لا توجد ملفات تقارير متاحة حاليًا من Google Play.",
                TotalDownloads: 0,
                PeriodDownloads: 0,
                ActiveDevices: 0,
                Daily: []);
        }

        var dailyMap = rows
            .GroupBy(r => r.Date)
            .ToDictionary(g => g.Key, g => g.Last());

        var filteredDaily = new List<StoreDayMetric>(days);
        var periodDownloads = 0;

        for (var d = fromDate; d <= todayUtc; d = d.AddDays(1))
        {
            var key = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (dailyMap.TryGetValue(key, out var metric))
            {
                filteredDaily.Add(metric);
                periodDownloads += metric.Downloads;
            }
            else
            {
                filteredDaily.Add(new StoreDayMetric(key, 0, 0, 0));
            }
        }

        // If Total User Installs column was 0/missing, fall back to sum of all parsed daily installs
        var allTimeDownloads = totalUserInstalls > 0
            ? totalUserInstalls
            : rows.Sum(r => r.Downloads);

        return new StorePlatformDto(
            Platform: "Android",
            Configured: true,
            Available: true,
            StatusMessage: null,
            TotalDownloads: allTimeDownloads,
            PeriodDownloads: periodDownloads,
            ActiveDevices: latestActiveDevices,
            Daily: filteredDaily);
    }

    private async Task<StorePlatformDto> FetchAppStoreAsync(int days, CancellationToken cancellationToken)
    {
        var configured = !string.IsNullOrWhiteSpace(_options.AppStoreIssuerId) &&
                         !string.IsNullOrWhiteSpace(_options.AppStoreKeyId) &&
                         (!string.IsNullOrWhiteSpace(_options.AppStorePrivateKeyP8) ||
                          !string.IsNullOrWhiteSpace(_options.AppStorePrivateKeyPath)) &&
                         !string.IsNullOrWhiteSpace(_options.AppStoreVendorNumber) &&
                         !string.IsNullOrWhiteSpace(_options.AppStoreSku);

        if (!configured)
        {
            return AppStoreUnavailable(
                configured: false,
                "إعدادات App Store Connect غير مكتملة على السيرفر.");
        }

        string privateKey;
        try
        {
            privateKey = !string.IsNullOrWhiteSpace(_options.AppStorePrivateKeyP8)
                ? _options.AppStorePrivateKeyP8
                : await File.ReadAllTextAsync(_options.AppStorePrivateKeyPath!, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Unable to read the configured App Store Connect API key file.");
            return AppStoreUnavailable(
                configured: true,
                "ملف مفتاح App Store Connect غير متاح للسيرفر.");
        }

        string token;
        try
        {
            token = CreateAppStoreToken(
                _options.AppStoreIssuerId!,
                _options.AppStoreKeyId!,
                privateKey,
                _clock.UtcNow);
        }
        catch (CryptographicException ex)
        {
            _logger.LogWarning(ex, "Unable to sign an App Store Connect API token.");
            return AppStoreUnavailable(
                configured: true,
                "تعذر استخدام مفتاح App Store Connect.");
        }

        var pacificTime = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(_clock.UtcNow, pacificTime));
        var dates = Enumerable.Range(0, days)
            .Select(offset => today.AddDays(-(days - offset - 1)))
            .ToArray();
        var results = new AppStoreDayResult?[days];

        try
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(0, days),
                new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
                async (index, ct) =>
                {
                    results[index] = await FetchAppStoreDayAsync(dates[index], token, ct);
                });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Unable to download App Store Connect Sales Reports.");
            return AppStoreUnavailable(configured: true, "تعذر الاتصال بخدمة تقارير Apple.");
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Unable to read an App Store Connect Sales Report.");
            return AppStoreUnavailable(configured: true, "تعذر قراءة تقرير Apple.");
        }

        var errorStatus = results.FirstOrDefault(result => result?.ErrorStatus is not null)?.ErrorStatus;
        var invalidData = results.Any(result => result?.InvalidData == true);
        if (errorStatus is not null)
        {
            _logger.LogWarning("App Store Connect Sales Reports returned HTTP {Status}.", (int)errorStatus.Value);
        }

        var hasReport = results.Any(result => result?.HasReport == true);
        if (!hasReport)
        {
            var statusMessage = errorStatus switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    "رفضت Apple المفتاح أو صلاحية تقارير المبيعات.",
                HttpStatusCode.TooManyRequests =>
                    "حدّدت Apple معدل الطلبات؛ حاول تحديث البيانات لاحقًا.",
                not null => "تعذر تنزيل تقارير App Store Connect.",
                _ when invalidData => "صيغة تقرير Apple غير متوقعة؛ لم تُعرض أرقام غير مؤكدة.",
                _ => "لا توجد تقارير Apple منشورة للفترة المحددة حتى الآن."
            };

            return AppStoreUnavailable(configured: true, statusMessage);
        }

        var daily = dates
            .Select((date, index) => new StoreDayMetric(
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                results[index]?.Downloads ?? 0,
                ActiveDevices: 0,
                Uninstalls: 0))
            .ToArray();
        var downloads = daily.Sum(metric => metric.Downloads);
        var partialStatus = errorStatus switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                "رفضت Apple بعض طلبات التقارير؛ البيانات المعروضة جزئية.",
            HttpStatusCode.TooManyRequests =>
                "حدّدت Apple معدل بعض الطلبات؛ البيانات المعروضة جزئية.",
            not null => "تعذر تنزيل بعض تقارير Apple؛ البيانات المعروضة جزئية.",
            _ when invalidData => "تعذر تحليل بعض تقارير Apple؛ البيانات المعروضة جزئية.",
            _ => null
        };

        return new StorePlatformDto(
            Platform: "iOS",
            Configured: true,
            Available: true,
            StatusMessage: partialStatus,
            TotalDownloads: downloads,
            PeriodDownloads: downloads,
            ActiveDevices: 0,
            Daily: daily);
    }

    private async Task<AppStoreDayResult> FetchAppStoreDayAsync(
        DateOnly date,
        string token,
        CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string>
        {
            ["filter[frequency]"] = "DAILY",
            ["filter[reportDate]"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["filter[reportSubType]"] = "SUMMARY",
            ["filter[reportType]"] = "SALES",
            ["filter[vendorNumber]"] = _options.AppStoreVendorNumber!,
            ["filter[version]"] = "1_0"
        };
        var queryString = string.Join("&", query.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

        var uriBuilder = new UriBuilder(Uri.UriSchemeHttps, "api.appstoreconnect.apple.com")
        {
            Path = "v1/salesReports",
            Query = queryString
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/a-gzip"));

        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new AppStoreDayResult(HasReport: false, Downloads: 0);
        }

        if (!response.IsSuccessStatusCode)
        {
            return new AppStoreDayResult(HasReport: false, Downloads: 0, response.StatusCode);
        }

        await using var compressed = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        var header = await reader.ReadLineAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(header))
        {
            return new AppStoreDayResult(HasReport: false, Downloads: 0, InvalidData: true);
        }

        var columns = header.Split('\t').Select(NormalizeReportField).ToArray();
        var skuIndex = Array.FindIndex(columns, column => column.Equals("SKU", StringComparison.OrdinalIgnoreCase));
        var typeIndex = Array.FindIndex(columns, column =>
            column.Equals("Product Type Identifier", StringComparison.OrdinalIgnoreCase));
        var unitsIndex = Array.FindIndex(columns, column => column.Equals("Units", StringComparison.OrdinalIgnoreCase));

        if (skuIndex < 0 || typeIndex < 0 || unitsIndex < 0)
        {
            _logger.LogWarning("App Store Connect Sales Report is missing expected download columns.");
            return new AppStoreDayResult(HasReport: false, Downloads: 0, InvalidData: true);
        }

        var downloads = 0;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var values = line.Split('\t');
            if (values.Length <= Math.Max(skuIndex, Math.Max(typeIndex, unitsIndex)) ||
                !NormalizeReportField(values[skuIndex]).Equals(_options.AppStoreSku, StringComparison.Ordinal) ||
                !NormalizeReportField(values[typeIndex]).Equals("1", StringComparison.Ordinal) ||
                !int.TryParse(NormalizeReportField(values[unitsIndex]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var units))
            {
                continue;
            }

            downloads += units;
        }

        return new AppStoreDayResult(HasReport: true, Downloads: downloads);
    }

    private static StorePlatformDto AppStoreUnavailable(bool configured, string statusMessage) =>
        new(
            Platform: "iOS",
            Configured: configured,
            Available: false,
            StatusMessage: statusMessage,
            TotalDownloads: 0,
            PeriodDownloads: 0,
            ActiveDevices: 0,
            Daily: []);

    private static string CreateAppStoreToken(string issuerId, string keyId, string privateKeyPem, DateTime nowUtc)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(new { alg = "ES256", kid = keyId, typ = "JWT" });
        var now = new DateTimeOffset(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            iss = issuerId,
            iat = now,
            exp = now + 15 * 60,
            aud = "appstoreconnect-v1"
        });
        var signingInput = $"{Base64Url(header)}.{Base64Url(payload)}";

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(privateKeyPem.Replace("\\n", "\n", StringComparison.Ordinal));
        var signature = ecdsa.SignData(
            Encoding.UTF8.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{signingInput}.{Base64Url(signature)}";
    }

    private static string NormalizeReportField(string value) =>
        value.Trim().Trim('"').TrimStart('\uFEFF');

    private sealed record AppStoreDayResult(
        bool HasReport,
        int Downloads,
        HttpStatusCode? ErrorStatus = null,
        bool InvalidData = false);

    private async Task<string> AcquireGoogleTokenAsync(string clientEmail, string privateKeyPem, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var headerJson = """{"alg":"RS256","typ":"JWT"}""";
        var claimsJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            iss = clientEmail,
            scope = "https://www.googleapis.com/auth/devstorage.read_only",
            aud = "https://oauth2.googleapis.com/token",
            iat = now,
            exp = now + 3600
        });

        var header = Base64Url(Encoding.UTF8.GetBytes(headerJson));
        var claims = Base64Url(Encoding.UTF8.GetBytes(claimsJson));
        var signingInput = $"{header}.{claims}";

        var normalizedPem = privateKeyPem.Replace("\\n", "\n", StringComparison.Ordinal);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(normalizedPem);
        var signature = rsa.SignData(Encoding.UTF8.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var assertion = $"{signingInput}.{Base64Url(signature)}";

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = assertion
        });

        var tokenEndpoint = new UriBuilder(Uri.UriSchemeHttps, "oauth2.googleapis.com") { Path = "token" }.Uri;
        using var resp = await _http.PostAsync(tokenEndpoint, content, cancellationToken);
        resp.EnsureSuccessStatusCode();
        var tokenResp = await resp.Content.ReadFromJsonAsync<GoogleOAuthResponse>(cancellationToken: cancellationToken);
        return tokenResp?.AccessToken ?? throw new InvalidOperationException("Google OAuth response did not contain access_token.");
    }

    private static List<string> EnumerateMonths(DateOnly from, DateOnly to)
    {
        var result = new List<string>();
        var cursor = new DateOnly(from.Year, from.Month, 1);
        var end = new DateOnly(to.Year, to.Month, 1);
        while (cursor <= end)
        {
            result.Add(cursor.ToString("yyyyMM", CultureInfo.InvariantCulture));
            cursor = cursor.AddMonths(1);
        }
        return result;
    }

    private static string DecodePlayCsv(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }
        return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
    }

    private static void ParsePlayInstallsCsv(string text, List<StoreDayMetric> rows, ref int totalUserInstalls, ref int latestActiveDevices)
    {
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
        {
            return;
        }

        var headers = lines[0].Split(',').Select(h => h.Trim().Trim('"')).ToArray();
        var dateIdx = Array.FindIndex(headers, h => h.Equals("Date", StringComparison.OrdinalIgnoreCase));
        var dailyDeviceIdx = Array.FindIndex(headers, h => h.Equals("Daily Device Installs", StringComparison.OrdinalIgnoreCase));
        var dailyUserIdx = Array.FindIndex(headers, h => h.Equals("Daily User Installs", StringComparison.OrdinalIgnoreCase));
        var installEventsIdx = Array.FindIndex(headers, h => h.Equals("Install events", StringComparison.OrdinalIgnoreCase));
        var uninstallIdx = Array.FindIndex(headers, h => h.Equals("Daily Device Uninstalls", StringComparison.OrdinalIgnoreCase));
        var totalUserIdx = Array.FindIndex(headers, h => h.Equals("Total User Installs", StringComparison.OrdinalIgnoreCase));
        var activeIdx = Array.FindIndex(headers, h => h.Equals("Active Device Installs", StringComparison.OrdinalIgnoreCase));

        if (dateIdx < 0)
        {
            return;
        }

        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split(',');
            if (cols.Length <= dateIdx)
            {
                continue;
            }

            var date = cols[dateIdx].Trim().Trim('"');
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                continue;
            }

            var downloads = ReadInt(cols, installEventsIdx);
            if (downloads == 0)
            {
                downloads = Math.Max(ReadInt(cols, dailyUserIdx), ReadInt(cols, dailyDeviceIdx));
            }

            var uninstalls = ReadInt(cols, uninstallIdx);
            var active = ReadInt(cols, activeIdx);
            var total = ReadInt(cols, totalUserIdx);

            if (total > totalUserInstalls)
            {
                totalUserInstalls = total;
            }
            if (active > 0)
            {
                latestActiveDevices = active;
            }

            rows.Add(new StoreDayMetric(date, downloads, active, uninstalls));
        }
    }

    private static int ReadInt(string[] cols, int index)
    {
        if (index < 0 || index >= cols.Length)
        {
            return 0;
        }
        return int.TryParse(cols[index].Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var val)
            ? val
            : 0;
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed class GoogleOAuthResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }
    }
}
