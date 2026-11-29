using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-ON-002: per-host request pacing. Each caller reserves the next free slot for its host (spaced 1/rate apart) and waits
/// for it, so any number of concurrent workers together never exceed the configured requests per second per host.
/// A rate of zero or less disables pacing.
/// GAP-25: when built with an <see cref="IHostRateGate"/>, the slot comes from the shared store, so every process together keeps the
/// per-host rate (one budget per host across crawl, backlink, discovery and link/image validation). Hosts longer than
/// <see cref="MaxSharedHostKeyLength"/> are paced in-process; if the gate fails, this limiter logs one Warning and paces in-process from then on.
/// </summary>
public sealed class HostRateLimiter
{
    /// <summary>GAP-25: longest host name the shared gate stores (crawl_host_rate_slots.host_key); longer hosts are paced in-process.</summary>
    public const int MaxSharedHostKeyLength = 255;

    private readonly TimeSpan _interval;
    private readonly Dictionary<string, DateTime> _nextSlot = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private readonly IHostRateGate? _shared;
    private readonly ILogger? _logger;
    private readonly string? _scopeLabel;
    private int _sharedFailed;

    /// <summary>In-process pacing only (one limiter per process or scope).</summary>
    public HostRateLimiter(double requestsPerSecond)
        : this(requestsPerSecond, null, null, null)
    {
    }

    /// <summary>
    /// GAP-25: pacing through the shared <paramref name="sharedGate"/> (null keeps in-process pacing). <paramref name="scopeLabel"/> names the
    /// caller in the one-time fallback Warning (for example "Backlink"); it must not contain a host, URL or other request data.
    /// </summary>
    public HostRateLimiter(double requestsPerSecond, IHostRateGate? sharedGate, ILogger? logger, string? scopeLabel)
    {
        _interval = requestsPerSecond > 0 ? TimeSpan.FromSeconds(1d / requestsPerSecond) : TimeSpan.Zero;
        _shared = sharedGate;
        _logger = logger;
        _scopeLabel = scopeLabel;
    }

    public async Task WaitAsync(string host, CancellationToken ct)
    {
        if (_interval == TimeSpan.Zero)
        {
            return;
        }

        TimeSpan delay;
        if (_shared is not null && Volatile.Read(ref _sharedFailed) == 0 && host.Length <= MaxSharedHostKeyLength)
        {
            try
            {
                delay = await _shared.ReserveAsync(host.ToLowerInvariant(), _interval, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Logged once per limiter (no host or URL in the log); this limiter keeps pacing in-process.
                if (Interlocked.Exchange(ref _sharedFailed, 1) == 0)
                {
                    _logger?.LogWarning(ex, "{Scope}: shared host rate limit unavailable; pacing in-process", _scopeLabel ?? "Host pacing");
                }
                delay = ReserveLocal(host);
            }
        }
        else
        {
            delay = ReserveLocal(host);
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, ct).ConfigureAwait(false);
        }
    }

    private TimeSpan ReserveLocal(string host)
    {
        lock (_gate)
        {
            var now = DateTime.UtcNow;
            var slot = _nextSlot.TryGetValue(host, out var next) && next > now ? next : now;
            _nextSlot[host] = slot + _interval;
            return slot - now;
        }
    }
}
