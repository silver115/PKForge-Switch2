using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using PKForge.App.Views;

namespace PKForge.Switch2;

/// <summary>The file picker on the Switch: a menu of the files in PKForge's SD card folder. The picked file is only
/// read (FileResult opens it read-only), and the save backups are never listed.</summary>
sealed class SdFilePicker(string root, Func<Page?> page) : IFilePicker
{
    public async Task<FileResult?> PickAsync(PickOptions? options = null)
    {
        if (SdFiles.Host(page()) is not { } grid)
            return null;
        var title = options?.PickerTitle ?? "Pick a file";
        var files = SdFiles.List(root, options?.FileTypes?.Value);
        if (files.Count == 0)
        {
            await PadMenu.ShowAsync(grid, title, $"There are no files in {root} yet. Copy one there first.", "OK");
            return null;
        }
        var choice = await PadMenu.ShowAsync(grid, title, $"Files in {root}", [.. files]);
        return choice is null ? null : new FileResult(Path.Combine(root, choice));
    }

    // shortcut: one file per pick, which every PKForge pick site needs today; a multi-select list when one doesn't.
    public async Task<IEnumerable<FileResult?>> PickMultipleAsync(PickOptions? options = null) =>
        await PickAsync(options) is { } file ? [file] : [];
}
