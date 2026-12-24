using RemkeepStudio.Core.Configuration;
using RemkeepStudio.Core.Models;

namespace RemkeepStudio.Core.Redis;

/// <summary>
/// Sentinel: what a connection is connected to, and a line in the Output window when its primary changes.
/// StackExchange.Redis finds the primary and follows a failover itself; see <see cref="ConnectionModel.GetServer"/>.
/// </summary>
public partial class RedisCommunicator
{
    /// <summary>Raised (with the connection's id) when a Sentinel connection's primary changes.</summary>
    public event EventHandler<string> PrimaryChanged;

    /// <summary>A Sentinel connection's service, primary, replicas and Sentinels; null for any other connection.</summary>
    public SentinelInfo GetSentinelInfo(string connectionId)
    {
        var connection = _connections[connectionId];

        if (!connection.IsSentinel)
        {
            return null;
        }

        var replicas = connection.GetConnection().GetServers()
            .Where(s => s.IsConnected && s.IsReplica)
            .Select(s => ConnectionModel.NodeName(s.EndPoint))
            .Order(StringComparer.Ordinal)
            .ToList();

        return new SentinelInfo(connection.ServiceName.Trim(), connection.CurrentPrimary, replicas,
            connection.Sentinels.Select(s => SentinelAddresses.Format(s.Host, s.Port)).ToList());
    }

    private void OnPrimaryChanged(ConnectionModel connection, string was, string now)
    {
        // A connection edited or removed since keeps no place in the Output window.
        if (!_connections.TryGetValue(connection.Id ?? "", out var current) || !ReferenceEquals(current, connection))
        {
            return;
        }

        LogOperation(connection.Id, null, "FAILOVER", connection.ServiceName, $"primary is now {now} (was {was})");
        PrimaryChanged?.Invoke(this, connection.Id);
    }
}
