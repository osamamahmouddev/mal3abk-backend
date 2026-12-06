// Simulated players browsing the API: each virtual user has its own client IP (CF-Connecting-IP, trusted from
// loopback in Development) and repeats a player session with think time. Steps through concurrency levels and
// reports throughput, latency percentiles and errors per level.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

// The API under test, e.g. http://127.0.0.1:5090 (a local copy, never production).
var baseUrl = args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("LOADGEN_BASE_URL") ?? throw new ArgumentException("Pass the API base URL.");
var levels = (args.Length > 1 ? args[1] : "50,100,200,400,800").Split(',').Select(int.Parse).ToArray();
var seconds = args.Length > 2 ? int.Parse(args[2]) : 45;
var thinkMs = args.Length > 3 ? int.Parse(args[3]) : 1000;

var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 2000, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
{ BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(30) };

var ids = new List<string>();
using (var doc = JsonDocument.Parse(await http.GetStringAsync("/api/v1/venues/explore?pageSize=50")))
    foreach (var v in doc.RootElement.GetProperty("items").EnumerateArray()) ids.Add(v.GetProperty("venueId").GetString()!);
var date = DateTime.UtcNow.AddHours(2).AddDays(1).ToString("yyyy-MM-dd");
Console.WriteLine($"venues sampled: {ids.Count}, levels: {string.Join(",", levels)}, {seconds}s each, think {thinkMs}ms");
Console.WriteLine("users | req/s | p50 ms | p95 ms | p99 ms | 5xx/timeouts | 429 | other 4xx");

foreach (var users in levels)
{
    var lat = new ConcurrentBag<double>();
    int s5 = 0, s429 = 0, s4 = 0, total = 0;
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
    async Task Call(string url, string ip)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("CF-Connecting-IP", ip);
            using var res = await http.SendAsync(req, HttpCompletionOption.ResponseContentRead);
            var code = (int)res.StatusCode;
            if (code >= 500) Interlocked.Increment(ref s5);
            else if (code == 429) Interlocked.Increment(ref s429);
            else if (code >= 400) Interlocked.Increment(ref s4);
        }
        catch { Interlocked.Increment(ref s5); }
        lat.Add(sw.Elapsed.TotalMilliseconds);
        Interlocked.Increment(ref total);
    }
    var started = Stopwatch.StartNew();
    var tasks = Enumerable.Range(0, users).Select(u => Task.Run(async () =>
    {
        var rnd = new Random(u * 7919);
        var ip = $"10.{(u >> 16) & 255}.{(u >> 8) & 255}.{u & 255}";
        await Task.Delay(rnd.Next(0, 2000));
        while (!stop.IsCancellationRequested)
        {
            var id = ids[rnd.Next(ids.Count)];
            foreach (var url in new[]
            {
                $"/api/v1/home?lat=30.04&lng=31.23",
                $"/api/v1/venues/explore?page={1 + rnd.Next(5)}&pageSize=10",
                $"/api/v1/venues/{id}",
                $"/api/v1/venues/{id}/pitches",
                $"/api/v1/venues/{id}/availability?date={date}",
            })
            {
                if (stop.IsCancellationRequested) break;
                await Call(url, ip);
                try { await Task.Delay(thinkMs / 2 + rnd.Next(thinkMs), stop.Token); } catch (OperationCanceledException) { break; }
            }
        }
    })).ToArray();
    await Task.WhenAll(tasks);
    var sorted = lat.OrderBy(x => x).ToArray();
    double P(double p) => sorted.Length == 0 ? 0 : sorted[Math.Min(sorted.Length - 1, (int)(p * sorted.Length))];
    Console.WriteLine($"{users,5} | {total / started.Elapsed.TotalSeconds,5:F0} | {P(.5),6:F0} | {P(.95),6:F0} | {P(.99),6:F0} | {s5,12} | {s429,3} | {s4,9}");
}
