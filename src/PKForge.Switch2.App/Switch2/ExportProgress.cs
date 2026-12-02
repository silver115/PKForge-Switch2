using System.Diagnostics;
using System.Globalization;

namespace PKForge.App.Services;

/// The line and bar of the window "Export all PKForge data" waits on, from the bytes DataArchive.Export has packed.
/// The time left is the average speed since the start, so one big file holds it still and then it catches up.
public sealed class ExportProgress(Action<string, double> show) : IProgress<(long Done, long Total)>
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _step = -1;

    public void Report((long Done, long Total) value)
    {
        var fraction = value.Total == 0 ? 1 : (double)value.Done / value.Total;
        // 200 steps at most, so thousands of small files cannot flood the main thread.
        var step = (int)(fraction * 200);
        if (step == _step && value.Done != value.Total)
            return;
        _step = step;
        show(Line(value.Done, value.Total, _clock.Elapsed), fraction);
    }

    public static string Line(long done, long total, TimeSpan elapsed)
    {
        var bytes = string.Create(CultureInfo.InvariantCulture, $"{done / 1e6:0.0} of {total / 1e6:0.0} MB");
        if (done >= total)
            return bytes + ", almost done";
        if (done == 0 || elapsed < TimeSpan.FromSeconds(2))
            return "Estimating time left...";
        var seconds = (long)Math.Ceiling((total - done) / (done / elapsed.TotalSeconds));
        return seconds < 60 ? $"{bytes}, about {seconds} s left"
            : seconds % 60 == 0 ? $"{bytes}, about {seconds / 60} min left"
            : $"{bytes}, about {seconds / 60} min {seconds % 60} s left";
    }
}
