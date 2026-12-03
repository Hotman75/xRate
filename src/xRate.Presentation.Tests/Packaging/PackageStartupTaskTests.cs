using xRate.Presentation.Shell;

namespace xRate.Presentation.Tests.Packaging;

/// <summary>
/// Phase 11 (T31) : démarrage avec Windows déclaré dans le manifeste de l'app, désactivé par défaut (activé seulement
/// par l'utilisateur), identifiant aligné sur <see cref="StartupTaskId"/> (sinon StartupTask.GetAsync échoue).
/// </summary>
[Trait("Packaging", "true")]
public class PackageStartupTaskTests
{
    [Fact]
    public void App_DeclaresASingleStartupTask()
    {
        var extension = Assert.Single(PackageManifestReader.DesktopExtensions("app", "windows.startupTask"));

        Assert.Equal("xRate.App.exe", (string?)extension.Attribute("Executable"));
        Assert.Equal("Windows.FullTrustApplication", (string?)extension.Attribute("EntryPoint"));
        Assert.Single(PackageManifestReader.StartupTasks("app"));
    }

    [Fact]
    public void StartupTask_IdMatchesTheConstant() =>
        Assert.Equal(StartupTaskId.Value, (string?)Assert.Single(PackageManifestReader.StartupTasks("app")).Attribute("TaskId"));

    [Fact]
    public void StartupTask_IsDisabledByDefault() =>
        Assert.Equal("false", (string?)Assert.Single(PackageManifestReader.StartupTasks("app")).Attribute("Enabled"));

    [Fact]
    public void StartupTask_DisplayNameIsTheBrand() =>
        Assert.Equal("xRate", (string?)Assert.Single(PackageManifestReader.StartupTasks("app")).Attribute("DisplayName"));

    [Fact]
    public void Extension_DeclaresNoStartupTask() =>
        Assert.Empty(PackageManifestReader.StartupTasks("ext"));
}
