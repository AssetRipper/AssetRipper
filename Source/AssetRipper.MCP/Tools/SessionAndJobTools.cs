using AssetRipper.Import;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace AssetRipper.MCP.Tools;

[McpServerToolType]
public sealed class SessionAndJobTools(RipperSession session, JobManager jobs, McpLogger logger)
{
	public const string ServerName = "AssetRipper.MCP";
	public const string ServerVersion = "1.0.0";

	[McpServerTool(Name = "get_server_info", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Server Info")]
	[Description("Returns AssetRipper version, MCP server version, current game load status, active background job (if any), and ID addressing rules.")]
	public ServerInfoDto GetServerInfo()
	{
		return new ServerInfoDto(
			ServerName,
			ServerVersion,
			AssetRipperRuntimeInformation.Build.Version ?? "Unknown",
			session.IsLoaded,
			session.LoadedPaths,
			jobs.GetActiveJobSummary(),
			"bundlePath='/' or '0/1'; collectionId='<bundlePath>:<idx>'; assetId='<collectionId>#<pathId>'; resourceId='<bundlePath>@<idx>'; failedFileId='<bundlePath>!<idx>'.");
	}

	[McpServerTool(Name = "load_game", ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, Title = "Load Game (Async)")]
	[Description("Starts an asynchronous job to load and process one or more Unity game files or directories. Returns a jobId immediately; poll get_job_status until status is Succeeded or Failed.")]
	public JobSummaryDto LoadGame(
		[Description("One or more absolute or relative local file/directory paths to load (e.g. game root folder, *_Data folder, APK, or AssetBundle files).")]
		string[] paths)
	{
		if (paths is null || paths.Length == 0)
		{
			throw new ArgumentException("Provide at least one path to load.", nameof(paths));
		}

		return jobs.StartExclusiveJob(
			kind: "LoadGame",
			targetPaths: paths,
			work: (ct, reportStatus) => Task.FromResult(session.LoadAndProcess(paths, ct, reportStatus)));
	}

	[McpServerTool(Name = "reset_session", ReadOnly = false, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Reset Session")]
	[Description("Unloads the currently loaded game data and frees memory. Fails if an async load/export job is currently running.")]
	public SimpleMessageDto ResetSession()
	{
		if (jobs.HasActiveJob)
		{
			JobSummaryDto? active = jobs.GetActiveJobSummary();
			throw new InvalidOperationException($"Cannot reset while job '{active?.JobId}' ({active?.Kind}) is running.");
		}

		session.Reset();
		return new SimpleMessageDto(true, "Session reset and memory released.");
	}

	[McpServerTool(Name = "get_job_status", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Job Status")]
	[Description("Gets the current status, stage message, result summary, error, and recent log entries of a background job. If jobId is omitted, returns the active or most recent job.")]
	public JobDetailDto GetJobStatus(
		[Description("Optional jobId returned by load_game or export_* tools. Omit to inspect the active or latest job.")]
		string? jobId = null,
		[Description("Number of recent log entries from this job to include (0-200, default 30).")]
		int recentLogCount = 30)
	{
		return jobs.GetJobDetail(jobId, recentLogCount)
			?? throw new InvalidOperationException(string.IsNullOrWhiteSpace(jobId)
				? "No jobs have been started in this session yet."
				: $"Job '{jobId}' was not found.");
	}

	[McpServerTool(Name = "list_jobs", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Jobs")]
	[Description("Lists recent background jobs (newest first) with their status, duration, and summary.")]
	public IReadOnlyList<JobSummaryDto> ListJobs(
		[Description("Maximum number of jobs to return (1-100, default 20).")]
		int limit = 20)
	{
		return jobs.ListJobs(limit);
	}

	[McpServerTool(Name = "cancel_job", ReadOnly = false, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Cancel Job")]
	[Description("Requests cancellation of a running or queued background job.")]
	public CancelJobResultDto CancelJob(
		[Description("The jobId to cancel.")]
		string jobId)
	{
		(bool found, bool requested, string message) = jobs.CancelJob(jobId);
		return new CancelJobResultDto(found, requested, message);
	}

	[McpServerTool(Name = "get_logs", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Logs")]
	[Description("Returns recent AssetRipper log entries from the in-memory ring buffer, optionally filtered by minimum level or keyword.")]
	public IReadOnlyList<LogEntryDto> GetLogs(
		[Description("Maximum number of entries to return (1-500, default 100).")]
		int count = 100,
		[Description("Optional minimum level: debug, verbose, info, warning, error.")]
		string? minLevel = null,
		[Description("Optional case-insensitive substring filter applied to message and category.")]
		string? contains = null,
		[Description("Optional sequence number; only return log entries with seq > sinceSeq.")]
		long? sinceSeq = null)
	{
		return logger.GetRecent(count, minLevel, contains, sinceSeq);
	}
}
