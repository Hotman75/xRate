namespace xRate.Presentation.Tests.Packaging;

/// <summary>Package versions: manifest = csproj, 4 parts, revision 0, at least 2.0.0.0.</summary>
[Trait("Packaging", "true")]
public class PackageVersionTests
{
    [Theory]
    [InlineData("app")]
    [InlineData("ext")]
    public void ManifestVersion_EqualsCsprojVersion(string package) =>
        Assert.Equal(PackageManifestReader.CsprojVersion(package), PackageManifestReader.ManifestVersion(package));

    [Theory]
    [InlineData("app")]
    [InlineData("ext")]
    public void Version_HasFourPartsAndRevisionZero(string package)
    {
        string version = PackageManifestReader.ManifestVersion(package);
        Assert.True(PackageManifestReader.IsFourPartVersion(version), $"Version à 4 parties attendue : {version}");
        Assert.Equal(0, System.Version.Parse(version).Revision);
    }

    [Theory]
    [InlineData("app")]
    [InlineData("ext")]
    public void Version_IsAtLeast2000(string package) =>
        Assert.True(System.Version.Parse(PackageManifestReader.ManifestVersion(package)) >= new Version(2, 0, 0, 0));
}
