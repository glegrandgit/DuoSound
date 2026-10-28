namespace DuoSound.Core;

public readonly record struct BufferStats(int Frames, int Capacity, long WrittenFrames,
    long RenderedFrames, long Underflows, long Overflows, double CorrectionPpm, long LastCaptureTicks)
{
    public long ConsumedFrames { get; init; }
    public long RequestedFrames { get; init; }
    public double CurrentGain { get; init; }
    public double TargetGain { get; init; }
}

/// <summary>Bounded stereo float FIFO, one capture producer / one render consumer.
/// All indices are frames. Fractional read phase keeps channel alignment at clock correction.</summary>
public sealed class AdaptiveBuffer
{
    public const int Rate = 48000;
    private readonly object gate = new();
    private readonly float[] samples;
    private int read, write, count, target = Rate * 180 / 1000;
    private double phase, correction;
    private float gain, desiredGain = .35f, fade;
    private bool primed;
    private long written, rendered, consumed, requested, underflows, overflows, lastTicks;
    public AdaptiveBuffer(int capacityFrames = Rate * 2)
    {
        if (capacityFrames < Rate) throw new ArgumentOutOfRangeException(nameof(capacityFrames));
        samples = new float[capacityFrames * 2];
    }
    public void SetVolume(double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        lock (gate) desiredGain = (float)Math.Clamp(value, 0, 1);
    }
    public void SetDelay(int milliseconds)
    {
        if (milliseconds is < 0 or > 400) throw new ArgumentOutOfRangeException(nameof(milliseconds));
        lock (gate) target = Rate * (180 + milliseconds) / 1000;
    }
    public void Push(ReadOnlySpan<float> stereo, long captureTicks)
    {
        if (stereo.Length % 2 != 0) throw new ArgumentException("Stereo frames required");
        lock (gate)
        {
            lastTicks = captureTicks;
            for (int i = 0; i < stereo.Length; i += 2)
            {
                if (count == samples.Length / 2)
                {
                    // A discontinuity is exceptional and observable; never grow or overwrite unread data silently.
                    read = (read + 1) % (samples.Length / 2); count--; overflows++;
                    phase = 0; fade = 0;
                }
                samples[write * 2] = Clean(stereo[i]);
                samples[write * 2 + 1] = Clean(stereo[i + 1]);
                write = (write + 1) % (samples.Length / 2); count++; written++;
            }
        }
    }
    private static float Clean(float x) => float.IsFinite(x) ? Math.Clamp(x, -1, 1) : 0;
    public void Render(Span<float> destination)
    {
        if (destination.Length % 2 != 0) throw new ArgumentException("Stereo frames required");
        lock (gate)
        {
            requested += destination.Length / 2;
            destination.Clear();
            if (!primed)
            {
                if (count < target + 2) return;
                primed = true; fade = 0; phase = 0;
            }
            // Account for half a render block so the queue centres on the target rather than its high edge.
            var error = (count - destination.Length / 4.0 - target) / Rate;
            var wanted = Math.Clamp(error * .05, -.003, .003);
            correction += Math.Clamp(wanted - correction, -.00001, .00001);
            var step = 1 + correction;
            for (int i = 0; i < destination.Length; i += 2)
            {
                if (count < 3)
                {
                    underflows++; primed = false; correction = 0; phase = 0;
                    // Fade the tail of this block towards silence (5 ms), then re-prime.
                    int start = Math.Max(0, i - 480);
                    for (int j = start; j < i; j++) destination[j] *= (float)(i - j) / Math.Max(1, i - start);
                    break;
                }
                gain += (desiredGain - gain) * .001f;
                fade = Math.Min(1, fade + 1f / 480);
                int next = (read + 1) % (samples.Length / 2);
                for (int c = 0; c < 2; c++)
                    destination[i + c] = Clean((float)(samples[read * 2 + c] * (1 - phase) + samples[next * 2 + c] * phase) * gain * fade);
                phase += step;
                int advance = (int)phase;
                phase -= advance;
                read = (read + advance) % (samples.Length / 2); count -= advance; consumed += advance; rendered++;
            }
        }
    }
    public BufferStats Stats { get { lock (gate) return new(count, samples.Length / 2, written, rendered,
        underflows, overflows, correction * 1e6, lastTicks) { ConsumedFrames=consumed, RequestedFrames=requested, CurrentGain=gain, TargetGain=desiredGain }; } }
    public void ResetStatistics()
    {
        lock (gate) { written = rendered = consumed = requested = underflows = overflows = lastTicks = 0; }
    }
    public void Clear()
    {
        lock (gate) { Array.Clear(samples); count = read = write = 0; phase = correction = 0; primed = false; fade = gain = 0; }
    }
}
