using StackExchange.Redis;

namespace RemkeepStudio.Core.ImportExport;

/// <summary>What the "#RemkeepStudio" row at the top of an export file records.</summary>
public sealed record ExportMarker(RedisType Type, string KeyName);
