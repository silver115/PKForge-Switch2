namespace PKForge.MauiLite;

/// <summary>How a flicked scroll slows down, close to Android's OverScroller: the speed falls by a factor of e every
/// 325 ms, so a flick at 2,000 units a second travels about 650 units, and it stops below 20 units a second.</summary>
static class Fling
{
    const double SlowdownMs = 325, Slowest = 20;

    /// <summary>How far a fling at <paramref name="velocity"/> (units a second) moves in
    /// <paramref name="elapsedMs"/>, and its speed after (0 once it has stopped).</summary>
    public static (double Distance, double Velocity) Step(double velocity, double elapsedMs)
    {
        var after = velocity * Math.Exp(-elapsedMs / SlowdownMs);
        var distance = (velocity - after) * SlowdownMs / 1000;
        return (distance, Math.Abs(after) < Slowest ? 0 : after);
    }
}
