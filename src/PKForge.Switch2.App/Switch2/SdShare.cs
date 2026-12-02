using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using PKForge.App.Views;

namespace PKForge.Switch2;

/// <summary>Share on the Switch: the file is copied to the SD card's PKForge/shared folder and its path is shown.</summary>
sealed class SdShare(string root, Func<Page?> page) : IShare
{
    public Task RequestAsync(ShareTextRequest request)
    {
        var folder = Path.Combine(root, "shared");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"text-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        File.WriteAllText(path, request.Text ?? request.Uri ?? "");
        return Tell(path);
    }

    // The copy runs off the UI thread, so a waiting window keeps moving during it.
    public async Task RequestAsync(ShareFileRequest request)
    {
        if (request.File is { } file)
            await Tell(await Task.Run(() => SdFiles.Keep(file.FullPath, root)));
    }

    public Task RequestAsync(ShareMultipleFilesRequest request)
    {
        var kept = request.Files.Select(file => SdFiles.Keep(file.FullPath, root)).ToList();
        return Tell(kept.Count == 1 ? kept[0] : $"{kept.Count} files in {Path.Combine(root, "shared")}");
    }

    Task Tell(string where) =>
        SdFiles.Host(page()) is { } grid ? PadMenu.ShowAsync(grid, "Saved to the SD card", where, "OK") : Task.CompletedTask;
}
