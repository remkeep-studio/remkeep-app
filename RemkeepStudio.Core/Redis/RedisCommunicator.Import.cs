using RemkeepStudio.Core.Enums;
using RemkeepStudio.Core.ImportExport;
using StackExchange.Redis;

namespace RemkeepStudio.Core.Redis;

/// <summary>Import: key types and writing imported rows back as keys.</summary>
public partial class RedisCommunicator
{
    public async Task<IReadOnlyList<RedisType>> GetKeyTypes(string connectionId, int databaseId, IReadOnlyList<string> keyNames)
    {
        var db = GetDatabase(connectionId, databaseId);
        var types = new RedisType[keyNames.Count];

        // Pipelined in chunks: one round trip per chunk instead of one per key.
        const int chunk = 500;

        for (var start = 0; start < keyNames.Count; start += chunk)
        {
            var end = Math.Min(start + chunk, keyNames.Count);
            var batch = db.CreateBatch();
            var tasks = new Task<RedisType>[end - start];

            for (var i = start; i < end; i++)
            {
                tasks[i - start] = batch.KeyTypeAsync(keyNames[i]);
            }

            batch.Execute();

            (await Task.WhenAll(tasks)).CopyTo(types, start);
        }

        return types;
    }

    /// <summary>
    /// Writes one key read from an import file. Skip and Replace run as one transaction: Skip only
    /// writes when the key is still missing at that moment, Replace deletes the old key and writes
    /// the new one without another client seeing it half done. Merge adds to whatever is there.
    /// </summary>
    /// <remarks>
    /// Not wrapped in Logged on purpose: an import writes thousands of keys, so the Import wizard
    /// logs one IMPORT line for the whole run instead (as BulkOperationLog does for other bulk work).
    /// </remarks>
    public async Task<bool> ImportKey(string connectionId, int databaseId, string keyName, RedisType type, IReadOnlyList<string[]> rows, ImportKeyMode mode)
    {
        EnsureWritable(connectionId, ImportCommand(type), databaseId, keyName);

        // Inside MULTI a refused XADD doesn't stop the rest, so Replace would delete the key and write only part
        // of it. Refuse entry IDs that XADD would refuse before anything is written.
        if (type == RedisType.Stream && StreamIdProblem(rows) is { } problem)
        {
            throw new InvalidOperationException($"{char.ToUpperInvariant(problem[0])}{problem[1..]} Nothing was written to this key.");
        }

        var db = GetDatabase(connectionId, databaseId);

        if (mode == ImportKeyMode.Merge)
        {
            var batch = db.CreateBatch();
            var merged = QueueImportWrites(batch, keyName, type, rows);
            batch.Execute();
            await Task.WhenAll(merged);
            return true;
        }

        var transaction = db.CreateTransaction();

        if (mode == ImportKeyMode.Skip)
        {
            transaction.AddCondition(Condition.KeyNotExists(keyName));
        }
        else
        {
            _ = transaction.KeyDeleteAsync(keyName);
        }

        var writes = QueueImportWrites(transaction, keyName, type, rows);

        if (!await transaction.ExecuteAsync())
        {
            // The key exists (Skip); the queued writes were canceled.
            return false;
        }

        // Inside MULTI a failing command (say, a stream ID lower than the previous one) does not
        // stop the others; its own task carries the error.
        await Task.WhenAll(writes);
        return true;
    }

    private static string ImportCommand(RedisType type)
    {
        return type switch
        {
            RedisType.String => "SET",
            RedisType.List => "RPUSH",
            RedisType.Set => "SADD",
            RedisType.SortedSet => "ZADD",
            RedisType.Hash => "HSET",
            RedisType.Stream => "XADD",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, $"{type} keys cannot be imported.")
        };
    }

    /// <summary>Queues the commands that write <paramref name="rows"/>, many values per command.</summary>
    private static List<Task> QueueImportWrites(IDatabaseAsync db, string key, RedisType type, IReadOnlyList<string[]> rows)
    {
        const int chunk = 1000;

        var tasks = new List<Task>();

        switch (type)
        {
            case RedisType.String:
                tasks.Add(db.StringSetAsync(key, rows[0][0]));
                break;
            case RedisType.List:
                foreach (var part in rows.Chunk(chunk))
                {
                    tasks.Add(db.ListRightPushAsync(key, [.. part.Select(r => (RedisValue)r[0])]));
                }
                break;
            case RedisType.Set:
                foreach (var part in rows.Chunk(chunk))
                {
                    tasks.Add(db.SetAddAsync(key, [.. part.Select(r => (RedisValue)r[0])]));
                }
                break;
            case RedisType.SortedSet:
                foreach (var part in rows.Chunk(chunk))
                {
                    tasks.Add(db.SortedSetAddAsync(key, [.. part.Select(ToSortedSetEntry)]));
                }
                break;
            case RedisType.Hash:
                foreach (var part in rows.Chunk(chunk))
                {
                    tasks.Add(db.HashSetAsync(key, [.. part.Select(r => new HashEntry(r[0], r[1]))]));
                }
                break;
            case RedisType.Stream:
                foreach (var row in rows)
                {
                    StreamFields.TryParse(row[1], out var fields, out _);
                    tasks.Add(db.StreamAddAsync(key, [.. fields.Select(f => new NameValueEntry(f.Field, f.Value))], row[0]));
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, $"{type} keys cannot be imported.");
        }

        return tasks;
    }

    /// <summary>
    /// Why XADD would refuse a stream's rows (IDs as "ms-seq", already checked by CsvImport): each ID has to be
    /// above 0-0 and above the one before it. Null when they are all right.
    /// </summary>
    internal static string StreamIdProblem(IReadOnlyList<string[]> rows)
    {
        (ulong Ms, ulong Seq) previous = (0, 0);

        foreach (var row in rows)
        {
            var id = row[0];
            var dash = id.IndexOf('-');

            if (dash <= 0 ||
                !ulong.TryParse(id.AsSpan(0, dash), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var ms) ||
                !ulong.TryParse(id.AsSpan(dash + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seq))
            {
                return $"\"{id}\" is not a stream entry ID (ms-seq).";
            }

            if ((ms, seq).CompareTo(previous) <= 0)
            {
                return previous == (0UL, 0UL)
                    ? $"the entry ID {id} has to be greater than 0-0."
                    : $"the entry ID {id} is not greater than the one before it ({previous.Ms}-{previous.Seq}); stream entries have to be in ascending order.";
            }

            previous = (ms, seq);
        }

        return null;
    }

    /// <summary>A "score,member" row as a sorted-set entry.</summary>
    private static SortedSetEntry ToSortedSetEntry(string[] row)
    {
        CsvImport.TryParseScore(row[0], out var score);
        return new SortedSetEntry(row[1], score);
    }
}
