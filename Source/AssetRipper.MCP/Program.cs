using AssetRipper.Import.Logging;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.MCP.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;

// Protect MCP stdio JSON-RPC framing on stdout by redirecting Console.Out to stderr.
// StdioServerTransport reads/writes raw OS standard handles (OpenStandardInput/OpenStandardOutput),
// so any stray Console.WriteLine in dependencies goes safely to stderr instead of corrupting frames.
Console.SetOut(Console.Error);

McpLogger mcpLogger = new(capacity: 4000, stderr: Console.Error);
Logger.Add(mcpLogger);
Logger.LogSystemInformation(SessionAndJobTools.ServerName);

RipperSession session = new(loadPersistedSettings: true);
using JobManager jobs = new(mcpLogger);

SessionAndJobTools sessionTools = new(session, jobs, mcpLogger);
BrowseAndSearchTools browseTools = new(session);
AssetInspectionTools inspectionTools = new(session);
DependencyTools dependencyTools = new(session);
AssemblyTools assemblyTools = new(session);
ConfigurationAndExportTools configAndExportTools = new(session, jobs);

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
	options.LogToStandardErrorThreshold = LogLevel.Trace;
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);

JsonSerializerOptions mcpToolJsonOptions = new(McpJsonUtilities.DefaultOptions)
{
	PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
	DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
};
mcpToolJsonOptions.TypeInfoResolverChain.Insert(0, McpJsonContext.Default);

builder.Services
	.AddMcpServer(options =>
	{
		options.ServerInfo = new Implementation
		{
			Name = SessionAndJobTools.ServerName,
			Version = SessionAndJobTools.ServerVersion,
		};
		options.ServerInstructions =
			"AssetRipper MCP Server (stdio). Heavy operations (load_game, export_unity_project, export_primary_content) are strictly asynchronous and return a jobId; poll get_job_status until Succeeded or Failed. Always paginate searches and slice large YAML/JSON/text outputs.";
	})
	.WithStdioServerTransport()
	.WithTools(sessionTools, mcpToolJsonOptions)
	.WithTools(browseTools, mcpToolJsonOptions)
	.WithTools(inspectionTools, mcpToolJsonOptions)
	.WithTools(dependencyTools, mcpToolJsonOptions)
	.WithTools(assemblyTools, mcpToolJsonOptions)
	.WithTools(configAndExportTools, mcpToolJsonOptions);

using IHost host = builder.Build();
await host.RunAsync();
