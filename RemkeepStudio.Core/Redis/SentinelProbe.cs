using System.Net;
using RemkeepStudio.Core.Configuration;
using RemkeepStudio.Core.Models;
using StackExchange.Redis;

namespace RemkeepStudio.Core.Redis;

/// <summary>
/// Asks each Sentinel of a connection, one by one, for the service's primary. StackExchange.Redis only says that
/// it couldn't connect; this tells a Sentinel that can't be reached from a server that isn't a Sentinel and from a
/// service name the Sentinel doesn't know, for Test Connection.
/// </summary>
public static class SentinelProbe
{
    /// <summary>
    /// One check per Sentinel in <paramref name="options"/>, in the same order. Each goes the way the connection
    /// would (TLS, sign-in, SSH tunnel and address map): the options are copied, not changed.
    /// </summary>
    public static async Task<IReadOnlyList<SentinelCheck>> CheckAsync(ConfigurationOptions options, string serviceName)
    {
        return await Task.WhenAll(options.EndPoints.Select(endPoint => CheckAsync(options, endPoint, serviceName)));
    }

    /// <summary>The message for a connection none of whose Sentinels named a primary.</summary>
    public static string Explain(IReadOnlyList<SentinelCheck> checks)
    {
        if (checks.Count == 1)
        {
            return $"{checks[0].Sentinel} {checks[0].Problem}.";
        }

        return "No Sentinel named a primary:\n" + string.Join("\n", checks.Select(c => $"{c.Sentinel}: {c.Problem}"));
    }

    /// <summary>What a working connection found, for Test Connection's message.</summary>
    public static string Describe(IReadOnlyList<SentinelCheck> checks, ConnectionMultiplexer connection)
    {
        var servers = connection.GetServers().Where(s => s.IsConnected).ToList();
        var primary = servers.FirstOrDefault(s => !s.IsReplica);
        var replicas = servers.Where(s => s.IsReplica).Select(s => ConnectionModel.NodeName(s.EndPoint)).ToList();
        var answered = checks.Count(c => c.Primary is not null);

        var lines = new List<string>
        {
            $"Primary: {(primary is null ? "none" : ConnectionModel.NodeName(primary.EndPoint))}",
            $"Replicas: {(replicas.Count == 0 ? "none" : string.Join(", ", replicas))}",
            $"Sentinels: {answered} of {checks.Count} answered"
        };

        lines.AddRange(checks.Where(c => c.Primary is null).Select(c => $"{c.Sentinel}: {c.Problem}"));

        var named = checks.Where(c => c.Primary is not null).Select(c => c.Primary).Distinct().ToList();

        if (named.Count > 1)
        {
            lines.Add($"The Sentinels disagree on the primary: {string.Join(", ", named)}");
        }

        return string.Join("\n", lines);
    }

    private static async Task<SentinelCheck> CheckAsync(ConfigurationOptions options, EndPoint endPoint, string serviceName)
    {
        var name = ConnectionModel.NodeName(endPoint);

        // Only this Sentinel, spoken to as a Sentinel, and not asked for a primary on connecting.
        var sentinel = options.Clone();
        sentinel.EndPoints.Clear();
        sentinel.EndPoints.Add(endPoint);
        sentinel.ServiceName = null;
        sentinel.CommandMap = CommandMap.Sentinel;
        sentinel.AbortOnConnectFail = true;

        ConnectionMultiplexer connection;

        try
        {
            connection = await ConnectionMultiplexer.ConnectAsync(sentinel);
        }
        catch (Exception ex)
        {
            return new SentinelCheck(name, null, $"can't be reached ({RedisCommunicator.ErrorText(ex)})");
        }

        await using (connection)
        {
            try
            {
                var reply = await connection.GetServer(endPoint).ExecuteAsync("SENTINEL", "GET-MASTER-ADDR-BY-NAME", serviceName);

                if (reply.IsNull || reply.Length < 2)
                {
                    return new SentinelCheck(name, null, $"doesn't know a primary named \"{serviceName}\"");
                }

                return new SentinelCheck(name, SentinelAddresses.Format((string)reply[0], (int)reply[1]), null);
            }
            catch (RedisServerException ex) when (ex.Message.Contains("unknown command", StringComparison.OrdinalIgnoreCase))
            {
                return new SentinelCheck(name, null, "is not a Sentinel (it may be the Redis server itself)");
            }
            catch (Exception ex)
            {
                return new SentinelCheck(name, null, RedisCommunicator.ErrorText(ex));
            }
        }
    }
}
