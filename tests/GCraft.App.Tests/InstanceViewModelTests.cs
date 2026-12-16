using GCraft.App.ViewModels;
using GCraft.Infrastructure.Instances;
using GCraft.Minecraft.Instances;
using Xunit;

namespace GCraft.App.Tests;

public sealed class InstanceViewModelTests : IDisposable
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));

    private InstanceViewModel CreateModel() => new(
        new InstanceManager(new JsonInstanceStore(root)), TestContext.Current.CancellationToken);

    [Fact]
    public async Task ActivatesOnCreationAndRestoresExplicitSelection()
    {
        var model = CreateModel();
        await model.LoadAsync();
        Assert.False(model.CreateCommand.CanExecute(null));
        Assert.False(model.SelectCommand.CanExecute(null));
        model.NewName = "Exploración";
        Assert.True(model.CreateCommand.CanExecute(null));
        await model.CreateAsync();
        var first = Assert.Single(model.Items);
        Assert.Equal(first, model.Selected);
        Assert.Empty(model.NewName);

        model.NewName = "Creativo";
        await model.CreateAsync();
        Assert.Equal("Creativo", model.Selected?.Name);
        model.Selected = model.Items.Single(i => i.Id == first.Id);
        Assert.True(model.SelectCommand.CanExecute(null));
        Assert.Contains("Creativo", model.Status);
        await model.SelectAsync();
        Assert.False(model.SelectCommand.CanExecute(null));

        var reopened = CreateModel();
        await reopened.LoadAsync();
        Assert.Equal(first, reopened.Selected);
        Assert.Equal(2, reopened.Items.Count);
    }

    [Fact]
    public async Task InvalidAndDuplicateNamesDoNotCreateFolders()
    {
        var model = CreateModel();
        model.NewName = "../otros";
        await model.CreateAsync();
        Assert.False(Directory.Exists(root));

        model.NewName = "Sur";
        await model.CreateAsync();
        model.NewName = "SUR";
        Assert.False(model.CreateCommand.CanExecute(null));
        await model.CreateAsync();
        Assert.Single(model.Items);
        Assert.Contains("Ya existe", model.Status);
    }

    [Fact]
    public async Task CorruptionIsReportedWithoutDisclosingPaths()
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, "Instances"));
        await File.WriteAllTextAsync(Path.Combine(dir.FullName, "active.json"), "{",
            TestContext.Current.CancellationToken);
        var model = CreateModel();
        await model.LoadAsync();
        Assert.DoesNotContain(root, model.Status);
        Assert.Contains("metadatos", model.Status);
        Assert.True(model.CanEdit);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
