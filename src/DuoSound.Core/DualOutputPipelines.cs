namespace DuoSound.Core;

/// <summary>Fan-out copies the original PCM into two separately owned queues.
/// No consumer can advance the other consumer's cursor or change its gain.</summary>
public sealed class DualOutputPipelines
{
    public AdaptiveBuffer First { get; } = new();
    public AdaptiveBuffer Second { get; } = new();
    public void Enqueue(ReadOnlySpan<float> stereo, long ticks)
    {
        First.Push(stereo,ticks);
        Second.Push(stereo,ticks);
    }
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
