using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects;
using AssetRipper.IO.Files;

namespace AssetRipper.Export.Tests;

internal class PathCasingRestorerTests
{
	private const string ProjectRoot = "/output/ExportedProject";
	private const string LowercaseDirectory = ProjectRoot + "/Assets/Resources/spriteassets/sub";
	private const string CanonicalDirectory = ProjectRoot + "/Assets/Resources/SpriteAssets/Sub";

	[Test]
	public async Task DirectoryCasingIsRestoredFromReference()
	{
		VirtualFileSystem fileSystem = new();
		CreateDirectory(fileSystem, "/reference/ExportedProject/Assets/Resources/SpriteAssets/Sub");
		CreateDirectory(fileSystem, LowercaseDirectory + "/sub");
		fileSystem.File.WriteAllText(LowercaseDirectory + "/icon.png", "content");
		fileSystem.File.WriteAllText(LowercaseDirectory + "/sub/data.txt", "data");

		FullConfiguration settings = new();
		settings.ExportRootPath = "/output";
		settings.ExportSettings.ReferenceProjectPath = "/reference";

		PathCasingRestorer.Restore(settings, fileSystem);

		await Assert.That(fileSystem.Directory.Exists(CanonicalDirectory)).IsTrue();
		await Assert.That(fileSystem.Directory.Exists(LowercaseDirectory)).IsFalse();
		await Assert.That(fileSystem.File.ReadAllText(CanonicalDirectory + "/icon.png")).IsEqualTo("content");
		await Assert.That(fileSystem.File.ReadAllText(CanonicalDirectory + "/sub/data.txt")).IsEqualTo("data");
	}

	[Test]
	public async Task NoReferenceLeavesPathsUnchanged()
	{
		VirtualFileSystem fileSystem = new();
		fileSystem.Directory.Create(LowercaseDirectory);

		FullConfiguration settings = new();
		settings.ExportRootPath = "/output";

		PathCasingRestorer.Restore(settings, fileSystem);

		await Assert.That(fileSystem.Directory.Exists(LowercaseDirectory)).IsTrue();
	}

	private static void CreateDirectory(FileSystem fileSystem, string path)
	{
		fileSystem.Directory.Create(path);
	}
}
