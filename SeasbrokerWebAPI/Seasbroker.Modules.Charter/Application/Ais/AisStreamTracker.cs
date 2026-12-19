using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seasbroker.Infrastructure.Persistence;

namespace Seasbroker.Modules.Charter.Application.Ais;

/// <summary>
/// Keeps vessel positions up to date from AISstream.io, a free live AIS feed. Configured under "AisStream":
/// ApiKey (free at https://aisstream.io), and optionally FlushSeconds and RefreshMinutes. With no ApiKey it does nothing.
/// Only vessels that have an MMSI are tracked; AISstream allows up to 50 MMSIs per connection, so larger fleets
/// use several connections. The MMSI list is re-read every RefreshMinutes so new vessels are picked up.
/// </summary>
public class AisStreamTracker : BackgroundService
{
    private const string StreamUrl = "wss://stream.aisstream.io/v0/stream";
    private const int MaxMmsiPerConnection = 50;

    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<AisStreamTracker> _logger;
    private ConcurrentDictionary<string, AisPosition> _pending = new();

    public AisStreamTracker(IServiceScopeFactory scopes, IConfiguration config, ILogger<AisStreamTracker> logger)
    {
        _scopes = scopes;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var section = _config.GetSection("AisStream");
        var apiKey = section["ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogInformation("AIS tracking is off: set AisStream:ApiKey to turn it on.");
            return;
        }

        var flushEvery = TimeSpan.FromSeconds(Math.Max(10, section.GetValue("FlushSeconds", 60)));
        var refreshEvery = TimeSpan.FromMinutes(Math.Max(1, section.GetValue("RefreshMinutes", 10)));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var mmsis = await LoadMmsisAsync(stoppingToken);
                if (mmsis.Count == 0)
                {
                    await Task.Delay(refreshEvery, stoppingToken);
                    continue;
                }

                using var round = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                round.CancelAfter(refreshEvery);

                var listeners = mmsis.Chunk(MaxMmsiPerConnection).Select(chunk => ListenAsync(apiKey, chunk, round.Token)).ToList();
                var flusher = FlushLoopAsync(flushEvery, round.Token);
                await Task.WhenAll([.. listeners, flusher]);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // End of a refresh round: reconnect with the current MMSI list.
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AIS tracking round failed; retrying in 30 seconds.");
                await SafeDelay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            finally
            {
                await FlushAsync(CancellationToken.None);
            }
        }
    }

    private async Task<List<string>> LoadMmsisAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SeasbrokerDbContext>();
        return await db.Vessels.Where(v => v.Mmsi != null).Select(v => v.Mmsi!).Distinct().ToListAsync(ct);
    }

    private async Task ListenAsync(string apiKey, string[] mmsis, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            using var socket = new ClientWebSocket();
            try
            {
                await socket.ConnectAsync(new Uri(StreamUrl), ct);

                // Must be sent within 3 seconds of connecting.
                var subscription = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
                {
                    ["APIKey"] = apiKey,
                    ["BoundingBoxes"] = new[] { new[] { new[] { -90.0, -180.0 }, new[] { 90.0, 180.0 } } },
                    ["FiltersShipMMSI"] = mmsis,
                    ["FilterMessageTypes"] = AisMessageParser.SubscribedTypes,
                });
                await socket.SendAsync(subscription, WebSocketMessageType.Text, true, ct);
                _logger.LogInformation("AIS tracking connected for {Count} vessel(s).", mmsis.Length);

                var buffer = new byte[16 * 1024];
                using var message = new MemoryStream();
                while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    var result = await socket.ReceiveAsync(buffer, ct);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    message.Write(buffer, 0, result.Count);
                    if (!result.EndOfMessage) continue;

                    var json = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                    message.SetLength(0);

                    if (AisMessageParser.TryParse(json, DateTime.UtcNow) is { } position)
                        _pending.AddOrUpdate(position.Mmsi, position, (_, old) => position.AtUtc >= old.AtUtc ? position : old);
                    else if (AisMessageParser.TryReadError(json) is { } error)
                        _logger.LogWarning("AISstream refused the subscription: {Error}", error);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AIS stream connection dropped; reconnecting in 15 seconds.");
            }

            if (socket.State == WebSocketState.Open)
            {
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None); } catch { /* already gone */ }
            }
            await SafeDelay(TimeSpan.FromSeconds(15), ct);
        }
    }

    private async Task FlushLoopAsync(TimeSpan every, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(every);
        while (await timer.WaitForNextTickAsync(ct)) await FlushAsync(ct);
    }

    private async Task FlushAsync(CancellationToken ct)
    {
        var batch = Interlocked.Exchange(ref _pending, new ConcurrentDictionary<string, AisPosition>());
        if (batch.IsEmpty) return;
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SeasbrokerDbContext>();
            var updated = await AisPositionWriter.ApplyAsync(db, batch.Values.ToList(), ct);
            _logger.LogDebug("AIS tracking saved {Count} vessel position(s).", updated);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Saving AIS positions failed; they will be replaced by the next reports.");
        }
    }

    private static async Task SafeDelay(TimeSpan delay, CancellationToken ct)
    {
        try { await Task.Delay(delay, ct); } catch (OperationCanceledException) { }
    }
}
