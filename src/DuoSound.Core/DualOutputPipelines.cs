namespace DuoSound.Core;

/// <summary>Compatibility adapter for the existing two-output session.
/// It uses the same general fan-out graph tested with up to ten outputs.</summary>
public sealed class DualOutputPipelines
{
    private readonly OutputGraph graph = new();
    public AdaptiveBuffer First { get; }
    public AdaptiveBuffer Second { get; }
    public DualOutputPipelines() { First = graph.Add("first"); Second = graph.Add("second"); }
    public void Enqueue(ReadOnlySpan<float> stereo, long ticks) => graph.Enqueue(stereo, ticks);
    public void SetLevels(double first, double second, int delay)
    {
        First.SetVolume(first);Second.SetVolume(second);
        First.SetDelay(Math.Max(0,-delay));Second.SetDelay(Math.Max(0,delay));
    }
    public void Reset()
    {
        First.Clear();Second.Clear();First.ResetStatistics();Second.ResetStatistics();
    }
}
