using PKForge.App.Services;

namespace PKForge.Switch2.App.Tests;

// The text and bar of the window "Export all PKForge data" waits on.
public sealed class ExportProgressTests
{
    [Theory]
    [InlineData(0L, 45_600_000L, 5, "Estimating time left...")]
    [InlineData(1_000_000L, 45_600_000L, 1, "Estimating time left...")]
    [InlineData(12_300_000L, 45_600_000L, 10, "12.3 of 45.6 MB, about 28 s left")]
    [InlineData(10_000_000L, 100_000_000L, 10, "10.0 of 100.0 MB, about 1 min 30 s left")]
    [InlineData(10_000_000L, 100_000_000L, 20, "10.0 of 100.0 MB, about 3 min left")]
    [InlineData(45_600_000L, 45_600_000L, 30, "45.6 of 45.6 MB, almost done")]
    [InlineData(0L, 0L, 0, "0.0 of 0.0 MB, almost done")]
    public void Line_ReadsTheBytesAndTheTimeLeft(long done, long total, int seconds, string expected) =>
        Assert.Equal(expected, ExportProgress.Line(done, total, TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Report_ShowsAtMost201Times_AndAlwaysTheLast()
    {
        var shown = new List<double>();
        var progress = new ExportProgress((_, fraction) => shown.Add(fraction));

        for (long i = 1; i <= 10_000; i++)
            progress.Report((i, 10_000));

        Assert.InRange(shown.Count, 1, 201);
        Assert.Equal(1, shown[^1]);
    }

    [Fact]
    public void Report_AnEmptyExportShowsAFullBar()
    {
        var shown = new List<(string Text, double Fraction)>();

        new ExportProgress((text, fraction) => shown.Add((text, fraction))).Report((0, 0));

        Assert.Equal([("0.0 of 0.0 MB, almost done", 1.0)], shown);
    }
}
