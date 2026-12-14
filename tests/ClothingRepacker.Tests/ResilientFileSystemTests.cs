using ClothingRepacker.Core.Services;

namespace ClothingRepacker.Tests;

public class ResilientFileSystemTests
{
    [Fact]
    public void DeleteFileRemovesReadOnlyFile()
    {
        var root = CreateRoot("delete-read-only-file");
        var path = Path.Combine(root, "locked.ymt");
        File.WriteAllText(path, "payload");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        ResilientFileSystem.DeleteFile(path);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void DeleteDirectoryRemovesTreeContainingReadOnlyFiles()
    {
        var root = CreateRoot("delete-read-only-tree");
        var nested = Path.Combine(root, "stream", "nested");
        Directory.CreateDirectory(nested);
        var path = Path.Combine(nested, "locked.ydd");
        File.WriteAllText(path, "drawable");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        ResilientFileSystem.DeleteDirectory(root, recursive: true);

        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void CopyFileOverwritesReadOnlyDestination()
    {
        var root = CreateRoot("copy-over-read-only");
        var source = Path.Combine(root, "source.ymt");
        var destination = Path.Combine(root, "destination.ymt");
        File.WriteAllText(source, "new");
        File.WriteAllText(destination, "old");
        File.SetAttributes(destination, FileAttributes.ReadOnly);

        ResilientFileSystem.CopyFile(source, destination, overwrite: true);

        Assert.Equal("new", File.ReadAllText(destination));
    }

    [Fact]
    public void CopyFileDoesNotPropagateReadOnlyToTheCopy()
    {
        var root = CreateRoot("copy-read-only-source");
        var source = Path.Combine(root, "source.ymt");
        var destination = Path.Combine(root, "copy.ymt");
        File.WriteAllText(source, "payload");
        File.SetAttributes(source, FileAttributes.ReadOnly);

        ResilientFileSystem.CopyFile(source, destination, overwrite: false);

        Assert.Equal(FileAttributes.ReadOnly, File.GetAttributes(source) & FileAttributes.ReadOnly);
        Assert.Equal((FileAttributes)0, File.GetAttributes(destination) & FileAttributes.ReadOnly);
    }

    [Fact]
    public void WriteAllTextReplacesReadOnlyFile()
    {
        var root = CreateRoot("write-read-only");
        var path = Path.Combine(root, "fxmanifest.lua");
        File.WriteAllText(path, "old");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        ResilientFileSystem.WriteAllText(path, "new");

        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void TryDeleteDirectoryReportsSuccessForAMissingPath()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"resilient-fs-missing-{Guid.NewGuid():N}");

        Assert.True(ResilientFileSystem.TryDeleteDirectory(missing, recursive: true, out var failure));
        Assert.Null(failure);
    }

    private static string CreateRoot(string name)
    {
        var root = Path.Combine(Path.GetTempPath(), $"resilient-fs-{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }
}
