using AssetRipper.Import.Logging;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.MCP.Tools;

namespace AssetRipper.MCP.Tests;

public class JobManagerAndToolsTests
{
	[Test]
	public async Task JobManager_EnforcesExclusivityAndTracksCompletion()
	{
		McpLogger logger = new(capacity: 200);
		using JobManager manager = new(logger);
		TaskCompletionSource<string> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

		JobSummaryDto job = manager.StartExclusiveJob("LoadGame", ["dummy"], async (ct, report) =>
		{
			report("Working...");
			logger.Log(LogType.Info, LogCategory.Import, "Simulated import step");
			return await gate.Task;
		});

		await Assert.That(job.JobId).IsEqualTo("job-0001");
		await Assert.That(manager.HasActiveJob).IsTrue();

		await Assert.That(() => manager.StartExclusiveJob("ExportUnityProject", ["out"], (_, _) => Task.FromResult("nope")))
			.Throws<InvalidOperationException>();

		gate.SetResult("Loaded ok");

		JobDetailDto? detail = null;
		for (int i = 0; i < 50; i++)
		{
			detail = manager.GetJobDetail(job.JobId, recentLogCount: 10);
			if (detail?.Status == nameof(JobStatus.Succeeded))
			{
				break;
			}
			await Task.Delay(20);
		}

		await Assert.That(detail).IsNotNull();
		await Assert.That(detail!.Status).IsEqualTo(nameof(JobStatus.Succeeded));
		await Assert.That(detail.ResultSummary).IsEqualTo("Loaded ok");
		await Assert.That(manager.HasActiveJob).IsFalse();
	}

	[Test]
	public async Task SettingsTools_UpdateAndReset_WorkAndValidateEnums()
	{
		McpLogger logger = new(capacity: 100);
		RipperSession session = new(loadPersistedSettings: false);
		using JobManager manager = new(logger);
		ConfigurationAndExportTools tools = new(session, manager);

		SettingsUpdateResultDto res = tools.UpdateSettings(
			scriptContentLevel: "Level1",
			imageExportFormat: "Jpeg",
			enablePrefabOutlining: true,
			defaultVersion: "2022.3.10f1");

		await Assert.That(res.Success).IsTrue();
		await Assert.That(res.UpdatedFields.Count).IsEqualTo(4);
		await Assert.That(res.CurrentSettings.Import.ScriptContentLevel).IsEqualTo("Level1");
		await Assert.That(res.CurrentSettings.Export.ImageExportFormat).IsEqualTo("Jpeg");
		await Assert.That(res.CurrentSettings.Processing.EnablePrefabOutlining).IsTrue();
		await Assert.That(res.CurrentSettings.Import.DefaultVersion).IsEqualTo("2022.3.10f1");

		await Assert.That(() => tools.UpdateSettings(imageExportFormat: "NotARealFormat"))
			.Throws<ArgumentException>();

		SettingsSnapshotDto reset = tools.ResetSettings();
		await Assert.That(reset.Export.ImageExportFormat).IsEqualTo("Png");
		await Assert.That(reset.Processing.EnablePrefabOutlining).IsFalse();
	}

	[Test]
	public async Task ValidateExportDirectory_RejectsProtectedSystemFolderNames()
	{
		await Assert.That(() => RipperSession.ValidateAndPrepareExportDirectory("Desktop"))
			.Throws<InvalidOperationException>();

		await Assert.That(() => RipperSession.ValidateAndPrepareExportDirectory(""))
			.Throws<ArgumentException>();
	}

	[Test]
	public async Task SessionTools_GetServerInfo_WorksWhenUnloaded()
	{
		McpLogger logger = new(capacity: 100);
		RipperSession session = new(loadPersistedSettings: false);
		using JobManager manager = new(logger);
		SessionAndJobTools tools = new(session, manager, logger);

		ServerInfoDto info = tools.GetServerInfo();
		await Assert.That(info.ServerName).IsEqualTo(SessionAndJobTools.ServerName);
		await Assert.That(info.IsLoaded).IsFalse();
		await Assert.That(info.ActiveJob).IsNull();
	}
}
