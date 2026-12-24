namespace RemkeepStudio.Core.Models;

/// <summary>
/// A Sentinel connection as it stands: the service, its current primary and connected replicas (host:port), and the
/// Sentinels the connection was given.
/// </summary>
public sealed record SentinelInfo(string ServiceName, string Primary, IReadOnlyList<string> Replicas, IReadOnlyList<string> Sentinels);
