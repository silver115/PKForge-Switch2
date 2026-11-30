using PKForge.Switch2;

namespace PKForge.Switch2.App.Tests;

// The files Share and the file picker use on the Switch: PKForge's folder on the SD card.
public sealed class SdFilesTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("sdfiles").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    void Make(string relative, string text = "x")
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [Fact]
    public void ListSkipsBackupsAndAppFolders()
    {
        Make("a.pk9");
        Make("save-backups/x.bin");
        Make("Data/y.json");
        Make("cache/c.bin");
        Make("logs/l.txt");
        Make("shared/z.zip");
        Assert.Equal(["a.pk9", "shared/z.zip"], SdFiles.List(_root));
    }

    // A pick that asks for images (the QR import) lists only images, as spec 8.5 says.
    [Fact]
    public void ListKeepsOnlyTheTypesAsked()
    {
        Make("qr.PNG");
        Make("team.jpg");
        Make("box.pk9");
        Assert.Equal(["qr.PNG", "team.jpg"], SdFiles.List(_root, Microsoft.Maui.Storage.FilePickerFileType.Images.Value));
    }

    [Fact]
    public void ListStopsAt500()
    {
        for (var i = 0; i < 600; i++)
            Make($"many/{i:D3}.pk9");
        Assert.Equal(500, SdFiles.List(_root).Count);
    }

    [Fact]
    public void KeepRenamesOnClash()
    {
        var source = Path.Combine(Directory.CreateTempSubdirectory("sdsource").FullName, "export.zip");
        File.WriteAllText(source, "zip");
        Assert.Equal(Path.Combine(_root, "shared", "export.zip"), SdFiles.Keep(source, _root));
        Assert.Equal(Path.Combine(_root, "shared", "export (2).zip"), SdFiles.Keep(source, _root));
    }

    [Fact]
    public void KeepNeverTouchesTheSource()
    {
        var source = Path.Combine(Directory.CreateTempSubdirectory("sdsource").FullName, "team.txt");
        File.WriteAllText(source, "team");
        var kept = SdFiles.Keep(source, _root);
        Assert.Equal("team", File.ReadAllText(source));
        Assert.Equal("team", File.ReadAllText(kept));
    }
}
