using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using SpocOrbit.Platform.Application.Crawling;

namespace SpocOrbit.Platform.Infrastructure.Common.Net;

/// <summary>
/// DG-ON-002: raised when a destination is rejected by the network policy. A subclass of <see cref="InvalidOperationException"/>
/// so existing callers keep working; the fetcher maps it to a "Blocked" outcome that is never retried. The message is generic on
/// purpose: it must not reveal which address or host matched.
/// </summary>
public sealed class SsrfBlockedException : InvalidOperationException
{
    public SsrfBlockedException(string message) : base(message) { }
}

/// <summary>Blocks requests to private, loopback, link-local and otherwise non-routable hosts (SSRF).</summary>
public static class SsrfGuard
{
    public static async Task EnsurePublicHostAsync(string host, CancellationToken ct)
    {
        // BE-ON-002: internal/metadata host names are refused before any DNS lookup.
        if (HostPolicy.IsForbiddenHostName(host))
        {
            throw new SsrfBlockedException("Refusing to reach an internal host.");
        }

        IPAddress[] addresses;
        try
        {
            addresses = IPAddress.TryParse(host, out var literal)
                ? new[] { literal }
                : await Dns.GetHostAddressesAsync(host, ct);
        }
        catch
        {
            throw new InvalidOperationException("Could not resolve host.");
        }

        if (addresses.Length == 0 || addresses.Any(IsPrivate))
        {
            throw new SsrfBlockedException("Refusing to reach a private or unroutable address.");
        }
    }

    /// <summary>
    /// DG-ON-002 DNS-rebinding defence, used as <c>SocketsHttpHandler.ConnectCallback</c>: the host is resolved here, every address is
    /// validated, and the socket connects to one of those validated addresses. The address that was checked is therefore the address
    /// that is contacted; a second, different DNS answer can no longer be used between check and connect.
    /// </summary>
    public static async ValueTask<Stream> ConnectGuardedAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var host = context.DnsEndPoint.Host;
        if (HostPolicy.IsForbiddenHostName(host))
        {
            throw new SsrfBlockedException("Refusing to reach an internal host.");
        }

        var addresses = IPAddress.TryParse(host, out var literal)
            ? new[] { literal }
            : await Dns.GetHostAddressesAsync(host, ct);
        if (addresses.Length == 0 || addresses.Any(IsPrivate))
        {
            throw new SsrfBlockedException("Refusing to reach a private or unroutable address.");
        }

        Exception? last = null;
        foreach (var ip in addresses)
        {
            var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(ip, context.DnsEndPoint.Port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                socket.Dispose();
                last = ex;
            }
        }
        throw new HttpRequestException("Could not connect to the host.", last);
    }

    /// <summary>True when the exception (or an inner exception) is a network-policy rejection.</summary>
    public static bool IsBlocked(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is SsrfBlockedException)
            {
                return true;
            }
            ex = ex.InnerException;
        }
        return false;
    }

    public static bool IsPrivate(IPAddress ip)
    {
        // BE-ON-002: IPv4-mapped (::ffff:a.b.c.d) is judged as the embedded IPv4, so it can no longer bypass the IPv4 rules.
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }
        if (IPAddress.IsLoopback(ip))
        {
            return true;
        }
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return b[0] == 0                                    // 0.0.0.0/8
                || b[0] == 10
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)  // 100.64.0.0/10 shared address space
                || b[0] == 127
                || (b[0] == 169 && b[1] == 254)                // link-local incl. 169.254.169.254 metadata
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 0 && (b[2] == 0 || b[2] == 2))  // 192.0.0.0/24, 192.0.2.0/24
                || (b[0] == 192 && b[1] == 88 && b[2] == 99)   // 192.88.99.0/24
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 198 && (b[1] == 18 || b[1] == 19)) // 198.18.0.0/15
                || (b[0] == 198 && b[1] == 51 && b[2] == 100)  // 198.51.100.0/24
                || (b[0] == 203 && b[1] == 0 && b[2] == 113)   // 203.0.113.0/24
                || b[0] >= 224;                                // multicast, reserved, broadcast
        }

        if (ip.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return true; // unknown family: refuse
        }
        // 64:ff9b::/96 (NAT64) is judged as the embedded IPv4.
        if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && b.Skip(4).Take(8).All(x => x == 0))
        {
            return IsPrivate(new IPAddress(b.Skip(12).ToArray()));
        }
        return ip.Equals(IPAddress.IPv6None)                    // ::
            || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal         // fe80::/10, fec0::/10
            || ip.IsIPv6Multicast                               // ff00::/8
            || (b[0] & 0xFE) == 0xFC                            // fc00::/7 unique local
            || (b[0] == 0x01 && b[1] == 0x00 && b.Skip(2).Take(6).All(x => x == 0))  // 100::/64 discard
            || (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8);        // 2001:db8::/32
    }
}
