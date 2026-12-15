using System.Xml.Linq;
using Xunit;

namespace GCraft.Core.Tests;

public sealed class CoreArchitectureTests
{
    private static readonly XDocument Project =
        XDocument.Load(Path.Combine(AppContext.BaseDirectory, "GCraft.Core.csproj"));

    [Fact]
    public void CoreDeclaresNoProjectOrPackageReferences()
    {
        Assert.Empty(Project.Descendants("ProjectReference"));
        Assert.Empty(Project.Descendants("PackageReference"));
    }

    [Fact]
    public void CoreDoesNotEnableWpf()
    {
        Assert.DoesNotContain(Project.Descendants("UseWPF"),
            element => string.Equals(element.Value, "true", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Project.Descendants("FrameworkReference"),
            element => ((string?)element.Attribute("Include"))?.StartsWith(
                "Microsoft.WindowsDesktop.App", StringComparison.OrdinalIgnoreCase) == true);
    }
}
