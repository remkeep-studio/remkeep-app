using System.Globalization;

namespace RemkeepStudio.Core.Configuration;

/// <summary>
/// The Host field of a Sentinel connection: one or more Sentinels separated by commas, semicolons or spaces, each
/// host or host:port ([::1]:26379 for IPv6). An entry without a port uses the connection's Port.
/// </summary>
public static class SentinelAddresses
{
    private static readonly char[] Separators = [',', ';', ' ', '\t', '\r', '\n'];

    /// <summary>The addresses in the order given, each once. Throws <see cref="FormatException"/> for an entry it can't read.</summary>
    public static IReadOnlyList<(string Host, int Port)> Parse(string hosts, int defaultPort)
    {
        var addresses = new List<(string Host, int Port)>();

        foreach (var entry in (hosts ?? "").Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            var address = ParseEntry(entry, defaultPort);

            if (!addresses.Contains(address))
            {
                addresses.Add(address);
            }
        }

        return addresses;
    }

    /// <summary>host:port, with an IPv6 address in brackets.</summary>
    public static string Format(string host, int port) =>
        host.Contains(':') ? $"[{host}]:{port}" : $"{host}:{port}";

    private static (string Host, int Port) ParseEntry(string entry, int defaultPort)
    {
        var host = entry;
        string portText = null;

        if (entry.StartsWith('['))
        {
            var end = entry.IndexOf(']');

            if (end < 0)
            {
                throw new FormatException($"\"{entry}\" is missing its closing bracket.");
            }

            host = entry[1..end];
            var rest = entry[(end + 1)..];

            if (rest.Length > 0)
            {
                if (rest[0] != ':')
                {
                    throw new FormatException($"\"{entry}\" is not a host or host:port.");
                }

                portText = rest[1..];
            }
        }
        // More than one colon without brackets is a bare IPv6 address.
        else if (entry.Count(c => c == ':') == 1)
        {
            var colon = entry.IndexOf(':');
            host = entry[..colon];
            portText = entry[(colon + 1)..];
        }

        if (host.Length == 0)
        {
            throw new FormatException($"\"{entry}\" has no host.");
        }

        if (portText is null)
        {
            return (host, defaultPort);
        }

        if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
        {
            throw new FormatException($"\"{entry}\" has no valid port.");
        }

        return (host, port);
    }
}
