using Microsoft.Maui.Controls;

namespace PKForge.Switch2;

/// <summary>PKForge's folder on the SD card (sdmc:/switch/PKForge on the console) as Share's target and the file
/// picker's source: the console has no share sheet and no system file picker.</summary>
static class SdFiles
{
    const int Most = 500;

    // The app's own folders, and the save backups nothing may pick and overwrite.
    static readonly HashSet<string> Skipped = new(["save-backups", "data", "cache", "logs"], StringComparer.OrdinalIgnoreCase);

    /// <summary>The files under <paramref name="root"/>, as paths relative to it with '/', sorted, at most 500; only
    /// those ending in one of <paramref name="types"/> (extensions such as ".png") when it names any.</summary>
    public static IReadOnlyList<string> List(string root, IEnumerable<string>? types = null)
    {
        var files = new List<string>();
        Walk(root, root, files);
        var wanted = types?.ToList() ?? [];
        if (wanted.Count > 0)
            files.RemoveAll(file => !wanted.Any(type => file.EndsWith(type, StringComparison.OrdinalIgnoreCase)));
        files.Sort(StringComparer.Ordinal);
        return files.Count > Most ? files[..Most] : files;
    }

    static void Walk(string root, string folder, List<string> files)
    {
        try
        {
            files.AddRange(Directory.EnumerateFiles(folder).Select(file => Path.GetRelativePath(root, file).Replace('\\', '/')));
            foreach (var sub in Directory.EnumerateDirectories(folder))
                if (!Skipped.Contains(Path.GetFileName(sub)))
                    Walk(root, sub, files);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A folder the card refuses to list is left out.
        }
    }

    /// <summary>Copies <paramref name="file"/> into root/shared, adding " (2)", " (3)"... to the name when it is
    /// taken, and returns the copy's path.</summary>
    public static string Keep(string file, string root)
    {
        var folder = Path.Combine(root, "shared");
        Directory.CreateDirectory(folder);
        var name = Path.GetFileNameWithoutExtension(file);
        var extension = Path.GetExtension(file);
        var target = Path.Combine(folder, name + extension);
        for (var n = 2; File.Exists(target); n++)
            target = Path.Combine(folder, $"{name} ({n}){extension}");
        File.Copy(file, target);
        return target;
    }

    /// <summary>The page's root grid, which PKForge's menus show inside.</summary>
    public static Grid? Host(Page? page) => page is ContentPage { Content: Grid grid } ? grid : null;
}
