using AssetRipper.Import.Logging;

namespace AssetRipper.MCP.Core;

public sealed record LogEntryDto(
	long Seq,
	DateTimeOffset TimestampUtc,
	string Level,
	string Category,
	string Message);

/// <summary>
/// Captures AssetRipper logs into an in-memory ring buffer and writes them to stderr
/// so stdout remains strictly reserved for MCP stdio JSON-RPC framing.
/// </summary>
public sealed class McpLogger : ILogger
{
	private readonly object _lock = new();
	private readonly Queue<LogEntryDto> _entries = new();
	private readonly int _capacity;
	private readonly TextWriter? _stderr;
	private long _nextSeq = 1;

	public McpLogger(int capacity = 4000, TextWriter? stderr = null)
	{
		_capacity = Math.Max(100, capacity);
		_stderr = stderr;
	}

	public long CurrentSeq
	{
		get
		{
			lock (_lock)
			{
				return _nextSeq - 1;
			}
		}
	}

	public void Log(LogType type, LogCategory category, string message)
	{
		string level = type.ToString();
		string cat = category.ToString();
		LogEntryDto entry;
		lock (_lock)
		{
			entry = new LogEntryDto(_nextSeq++, DateTimeOffset.UtcNow, level, cat, message);
			_entries.Enqueue(entry);
			while (_entries.Count > _capacity)
			{
				_entries.Dequeue();
			}
		}

		if (_stderr is not null)
		{
			try
			{
				_stderr.WriteLine($"[{entry.TimestampUtc:HH:mm:ss} {level} {cat}] {message}");
			}
			catch
			{
				// Ignore stderr write failures.
			}
		}
	}

	public void BlankLine(int numLines)
	{
		// Intentionally omitted from structured ring buffer.
	}

	public IReadOnlyList<LogEntryDto> GetRecent(
		int count = 100,
		string? minLevel = null,
		string? contains = null,
		long? sinceSeq = null,
		long? untilSeq = null)
	{
		count = Math.Clamp(count, 1, 500);
		int minSeverity = ParseSeverity(minLevel);

		List<LogEntryDto> snapshot;
		lock (_lock)
		{
			snapshot = new List<LogEntryDto>(_entries);
		}

		IEnumerable<LogEntryDto> query = snapshot;
		if (sinceSeq.HasValue)
		{
			query = query.Where(e => e.Seq > sinceSeq.Value);
		}
		if (untilSeq.HasValue)
		{
			query = query.Where(e => e.Seq <= untilSeq.Value);
		}
		if (minSeverity > 0)
		{
			query = query.Where(e => ParseSeverity(e.Level) >= minSeverity);
		}
		if (!string.IsNullOrWhiteSpace(contains))
		{
			query = query.Where(e =>
				e.Message.Contains(contains, StringComparison.OrdinalIgnoreCase) ||
				e.Category.Contains(contains, StringComparison.OrdinalIgnoreCase));
		}

		List<LogEntryDto> filtered = query.ToList();
		if (filtered.Count <= count)
		{
			return filtered;
		}
		return filtered.GetRange(filtered.Count - count, count);
	}

	private static int ParseSeverity(string? level)
	{
		if (string.IsNullOrWhiteSpace(level))
		{
			return 0;
		}

		return level.Trim().ToLowerInvariant() switch
		{
			"debug" => 1,
			"verbose" => 2,
			"info" or "information" => 3,
			"warn" or "warning" => 4,
			"error" => 5,
			_ => 0,
		};
	}
}
