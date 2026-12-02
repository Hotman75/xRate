namespace xRate.Presentation.Tests.Packaging;

/// <summary>Identité des paquets figée (phase 9, T3) : un changement ferait perdre la mise à jour ou le nom réservé du Store.</summary>
[Trait("Packaging", "true")]
public class PackageIdentityTests
{
    private const string Publisher = "CN=CA938298-1CC2-4C29-B546-D8367F20D6A1";

    [Theory]
    [InlineData("app", "OthmanAMOR.55979B0A02F44")]
    [InlineData("ext", "OthmanAMOR.xRate-CommandPaletteExtension")]
    public void Name_IsFrozen(string package, string expected) =>
        Assert.Equal(expected, PackageManifestReader.IdentityName(package));

    [Theory]
    [InlineData("app")]
    [InlineData("ext")]
    public void Publisher_IsFrozen(string package) =>
        Assert.Equal(Publisher, PackageManifestReader.IdentityPublisher(package));

    [Theory]
    [InlineData("app", "de75ec5b-3717-4df6-8085-9b0eac5f5105")]
    [InlineData("ext", "277a8c52-34b3-4323-bb7e-6dcacf6d0863")]
    public void PhoneProductId_IsFrozen(string package, string expected) =>
        Assert.Equal(expected, PackageManifestReader.PhoneProductId(package));

    [Fact]
    public void Extension_KeepsItsComClassAndAppExtension()
    {
        Assert.Contains("12b369dd-0fb9-43e0-a62a-41a414ffc0e7", PackageManifestReader.ComClassIds("ext"));
        Assert.Contains(("com.microsoft.commandpalette", "xrate"), PackageManifestReader.AppExtensions("ext"));
    }

    /// <summary>
    /// CLSID des serveurs COM de l'app (phase 6) : les changer casserait le widget épinglé, la tâche de fond inscrite
    /// et l'activation des notifications déjà affichées après une mise à jour.
    /// </summary>
    [Fact]
    public void App_KeepsItsComClassIds()
    {
        var ids = PackageManifestReader.ComClassIds("app");

        Assert.Contains("4b25b0ef-e57b-4824-a48d-75e67bdc608e", ids); // fournisseur du widget
        Assert.Contains("e6faa4ae-d5d5-4020-a4c8-e5cc23756a29", ids); // tâche de fond (vérification des taux)
        Assert.Contains("f699f28e-b5ea-4e11-91d2-25c3294752e1", ids); // activation des notifications
    }

    [Fact]
    public void App_KeepsItsProtocolAndWidgetExtension()
    {
        Assert.Contains("xrate", PackageManifestReader.Protocols("app"));
        Assert.Contains(("com.microsoft.windows.widgets", "xRateWidgets"), PackageManifestReader.AppExtensions("app"));
    }

    [Theory]
    [InlineData("app", "xRate: Currency Converter")]
    [InlineData("ext", "xRate for Command Palette")]
    public void DisplayName_IsFrozen(string package, string expected) =>
        Assert.Equal(expected, PackageManifestReader.PackageDisplayName(package));
}
