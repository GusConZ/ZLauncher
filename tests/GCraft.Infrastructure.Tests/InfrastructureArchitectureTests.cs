using System.Xml.Linq;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class InfrastructureArchitectureTests
{
    [Fact]
    public void InfrastructureReferencesOnlyCoreAmongProjects()
    {
        var project = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "GCraft.Infrastructure.csproj"));
        var reference = Assert.Single(project.Descendants("ProjectReference"));
        var path = (string?)reference.Attribute("Include");

        Assert.Equal("../GCraft.Core/GCraft.Core.csproj", path?.Replace('\\', '/'));
    }
}
