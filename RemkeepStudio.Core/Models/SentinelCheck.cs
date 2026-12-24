namespace RemkeepStudio.Core.Models;

/// <summary>
/// What one Sentinel said about a service: the primary it names (host:port), or why it couldn't say.
/// </summary>
public sealed record SentinelCheck(string Sentinel, string Primary, string Problem);
