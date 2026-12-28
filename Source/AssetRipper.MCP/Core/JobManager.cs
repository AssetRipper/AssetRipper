using AssetRipper.Import.Logging;

namespace AssetRipper.MCP.Core;

public enum JobStatus
{
	Queued,
	Running,
	Succeeded,
	Failed,
	Cancelled,
}

public sealed record JobSummaryDto(
	string JobId,
	string Kind,
	string Status,
	string? StatusMessage,
	DateTimeOffset CreatedAtUtc,
	DateTimeOffset? StartedAtUtc,
	DateTimeOffset? FinishedAtUtc,
	double? DurationSeconds,
	IReadOnlyList<string> TargetPaths,
	string? ResultSummary,
	string? Error);

public sealed record JobDetailDto(
	string JobId,
	string Kind,
	string Status,
	string? StatusMessage,
	DateTimeOffset CreatedAtUtc,
	DateTimeOffset? StartedAtUtc,
	DateTimeOffset? FinishedAtUtc,
	double? DurationSeconds,
	IReadOnlyList<string> TargetPaths,
	string? ResultSummary,
	string? Error,
	IReadOnlyList<LogEntryDto> RecentLogs);

/// <summary>
/// Manages exclusive asynchronous background jobs (load / export) with status tracking and log slicing.
/// </summary>
public sealed class JobManager : IDisposable
{
	private sealed class JobRecord
	{
		public required string JobId { get; init; }
		public required string Kind { get; init; }
		public required IReadOnlyList<string> TargetPaths { get; init; }
		public required DateTimeOffset CreatedAtUtc { get; init; }
		public required CancellationTokenSource Cts { get; init; }
		public long StartLogSeq { get; set; }
		public long? EndLogSeq { get; set; }
		public JobStatus Status { get; set; } = JobStatus.Queued;
		public string? StatusMessage { get; set; }
		public DateTimeOffset? StartedAtUtc { get; set; }
		public DateTimeOffset? FinishedAtUtc { get; set; }
		public string? ResultSummary { get; set; }
		public string? Error { get; set; }
	}

	private readonly object _lock = new();
	private readonly List<JobRecord> _jobs = new();
	private readonly Dictionary<string, JobRecord> _jobsById = new(StringComparer.OrdinalIgnoreCase);
	private readonly McpLogger _logger;
	private JobRecord? _activeJob;
	private long _counter;
	private bool _disposed;

	public JobManager(McpLogger logger)
	{
		_logger = logger;
		Logger.OnStatusChanged += HandleStatusChanged;
	}

	public bool HasActiveJob
	{
		get
		{
			lock (_lock)
			{
				return _activeJob is not null;
			}
		}
	}

	public JobSummaryDto? GetActiveJobSummary()
	{
		lock (_lock)
		{
			return _activeJob is null ? null : ToSummary(_activeJob);
		}
	}

	public JobSummaryDto StartExclusiveJob(
		string kind,
		IReadOnlyList<string> targetPaths,
		Func<CancellationToken, Action<string>, Task<string>> work)
	{
		JobRecord record;
		lock (_lock)
		{
			if (_activeJob is not null)
			{
				throw new InvalidOperationException(
					$"Another mutating job is already running: {_activeJob.JobId} ({_activeJob.Kind}, status={_activeJob.Status}). Wait for it to finish or cancel it first.");
			}

			long id = Interlocked.Increment(ref _counter);
			record = new JobRecord
			{
				JobId = $"job-{id:D4}",
				Kind = kind,
				TargetPaths = targetPaths.ToArray(),
				CreatedAtUtc = DateTimeOffset.UtcNow,
				Cts = new CancellationTokenSource(),
				StartLogSeq = _logger.CurrentSeq,
				Status = JobStatus.Queued,
				StatusMessage = "Queued",
			};

			_jobs.Add(record);
			_jobsById[record.JobId] = record;
			_activeJob = record;
		}

		_ = Task.Run(async () =>
		{
			lock (_lock)
			{
				record.Status = JobStatus.Running;
				record.StartedAtUtc = DateTimeOffset.UtcNow;
				record.StatusMessage = "Starting...";
				record.StartLogSeq = _logger.CurrentSeq;
			}

			try
			{
				record.Cts.Token.ThrowIfCancellationRequested();
				string summary = await work(record.Cts.Token, status =>
				{
					lock (_lock)
					{
						record.StatusMessage = status;
					}
				}).ConfigureAwait(false);

				lock (_lock)
				{
					record.Status = record.Cts.IsCancellationRequested ? JobStatus.Cancelled : JobStatus.Succeeded;
					record.ResultSummary = summary;
					record.StatusMessage = record.Status == JobStatus.Cancelled ? "Cancelled" : "Completed";
					record.FinishedAtUtc = DateTimeOffset.UtcNow;
					record.EndLogSeq = _logger.CurrentSeq;
					if (ReferenceEquals(_activeJob, record))
					{
						_activeJob = null;
					}
				}
			}
			catch (OperationCanceledException)
			{
				lock (_lock)
				{
					record.Status = JobStatus.Cancelled;
					record.StatusMessage = "Cancelled";
					record.Error = "Job was cancelled.";
					record.FinishedAtUtc = DateTimeOffset.UtcNow;
					record.EndLogSeq = _logger.CurrentSeq;
					if (ReferenceEquals(_activeJob, record))
					{
						_activeJob = null;
					}
				}
			}
			catch (Exception ex)
			{
				Logger.Error(LogCategory.General, $"Job {record.JobId} ({record.Kind}) failed", ex);
				lock (_lock)
				{
					record.Status = JobStatus.Failed;
					record.StatusMessage = "Failed";
					record.Error = $"{ex.GetType().Name}: {ex.Message}";
					record.FinishedAtUtc = DateTimeOffset.UtcNow;
					record.EndLogSeq = _logger.CurrentSeq;
					if (ReferenceEquals(_activeJob, record))
					{
						_activeJob = null;
					}
				}
			}
			finally
			{
				record.Cts.Dispose();
			}
		});

		lock (_lock)
		{
			return ToSummary(record);
		}
	}

	public JobDetailDto? GetJobDetail(string? jobId, int recentLogCount = 30)
	{
		JobRecord? record;
		lock (_lock)
		{
			if (string.IsNullOrWhiteSpace(jobId))
			{
				record = _activeJob ?? (_jobs.Count > 0 ? _jobs[^1] : null);
			}
			else
			{
				_jobsById.TryGetValue(jobId.Trim(), out record);
			}

			if (record is null)
			{
				return null;
			}

			JobSummaryDto summary = ToSummary(record);
			long startSeq = record.StartLogSeq;
			long? endSeq = record.EndLogSeq;
			IReadOnlyList<LogEntryDto> logs = _logger.GetRecent(
				count: Math.Clamp(recentLogCount, 0, 200) is 0 ? 1 : Math.Clamp(recentLogCount, 1, 200),
				sinceSeq: startSeq,
				untilSeq: endSeq);
			if (recentLogCount <= 0)
			{
				logs = [];
			}

			return new JobDetailDto(
				summary.JobId,
				summary.Kind,
				summary.Status,
				summary.StatusMessage,
				summary.CreatedAtUtc,
				summary.StartedAtUtc,
				summary.FinishedAtUtc,
				summary.DurationSeconds,
				summary.TargetPaths,
				summary.ResultSummary,
				summary.Error,
				logs);
		}
	}

	public IReadOnlyList<JobSummaryDto> ListJobs(int limit = 20)
	{
		limit = Math.Clamp(limit, 1, 100);
		lock (_lock)
		{
			return _jobs
				.AsEnumerable()
				.Reverse()
				.Take(limit)
				.Select(ToSummary)
				.ToList();
		}
	}

	public (bool Found, bool CancelRequested, string Message) CancelJob(string jobId)
	{
		lock (_lock)
		{
			if (!_jobsById.TryGetValue(jobId.Trim(), out JobRecord? record))
			{
				return (false, false, $"Job '{jobId}' not found.");
			}

			if (record.Status is not (JobStatus.Queued or JobStatus.Running))
			{
				return (true, false, $"Job '{jobId}' is already finished with status '{record.Status}'.");
			}

			try
			{
				record.Cts.Cancel();
				record.StatusMessage = "Cancellation requested (waiting for current native stage to yield)...";
				return (true, true, $"Cancellation requested for job '{jobId}'. Note: underlying AssetRipper synchronous stages may take time to stop.");
			}
			catch (ObjectDisposedException)
			{
				return (true, false, $"Job '{jobId}' already completed.");
			}
		}
	}

	private void HandleStatusChanged(string newStatus, object? context)
	{
		lock (_lock)
		{
			if (_activeJob is not null && !string.IsNullOrWhiteSpace(newStatus))
			{
				_activeJob.StatusMessage = context is null ? newStatus : $"{newStatus}: {context}";
			}
		}
	}

	private static JobSummaryDto ToSummary(JobRecord record)
	{
		double? duration = null;
		if (record.StartedAtUtc.HasValue)
		{
			DateTimeOffset end = record.FinishedAtUtc ?? DateTimeOffset.UtcNow;
			duration = Math.Round((end - record.StartedAtUtc.Value).TotalSeconds, 2);
		}

		return new JobSummaryDto(
			record.JobId,
			record.Kind,
			record.Status.ToString(),
			record.StatusMessage,
			record.CreatedAtUtc,
			record.StartedAtUtc,
			record.FinishedAtUtc,
			duration,
			record.TargetPaths,
			record.ResultSummary,
			record.Error);
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			Logger.OnStatusChanged -= HandleStatusChanged;
		}
	}
}
