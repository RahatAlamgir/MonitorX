namespace MonitorX.Core.Video;

/// <summary>
/// Wi-Fi quality control. Steps the video bitrate down when the link struggles (frames being dropped or a
/// long round-trip time) and back up, slowly, once it has been calm for a while.
/// Call <see cref="Update"/> on a fixed tick (for example every 3 seconds).
/// </summary>
public sealed class BitrateAdapter
{
    public const int MinKbps = 2500;
    public const int DropsToReduce = 5;
    public const int SlowRttMs = 150;
    public const int CalmTicksToIncrease = 10;

    private int _configured;
    private int _calm;

    public int CurrentKbps { get; private set; }

    public BitrateAdapter(int configuredKbps) => SetConfigured(configuredKbps);

    /// <summary>The user's chosen bitrate changed: start again from it.</summary>
    public void SetConfigured(int kbps)
    {
        _configured = kbps;
        CurrentKbps = kbps;
        _calm = 0;
    }

    /// <summary>Returns the new bitrate if it changed, otherwise null.</summary>
    public int? Update(long droppedSinceLastTick, int roundTripMs)
    {
        int floor = Math.Min(MinKbps, _configured);

        if (droppedSinceLastTick >= DropsToReduce || roundTripMs > SlowRttMs)
        {
            _calm = 0;
            int lower = Math.Max(floor, (int)(CurrentKbps * 0.75));
            if (lower >= CurrentKbps) return null;
            CurrentKbps = lower;
            return lower;
        }

        if (CurrentKbps < _configured && ++_calm >= CalmTicksToIncrease)
        {
            _calm = 0;
            CurrentKbps = Math.Min(_configured, (int)(CurrentKbps * 1.2) + 1);
            return CurrentKbps;
        }
        return null;
    }
}
