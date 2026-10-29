namespace DuoSound.Core;

/// <summary>A bounded independent PCM FIFO for each selected endpoint.
/// Membership and fan-out are serialized so that a successful removal has a
/// precise boundary with capture callbacks. Playback never takes this lock.</summary>
public sealed class OutputGraph
{
    public const int MaximumOutputs = 10;
    private readonly object gate = new();
    private readonly Dictionary<string, AdaptiveBuffer> outputs = new(StringComparer.Ordinal);
    public IReadOnlyList<string> EndpointIds { get { lock (gate) return outputs.Keys.ToArray(); } }

    public AdaptiveBuffer Add(string endpointId, double volume = .35, int delayMs = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        if (!double.IsFinite(volume) || volume is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(volume));
        if (delayMs is < 0 or > 400) throw new ArgumentOutOfRangeException(nameof(delayMs));
        lock (gate)
        {
            if (outputs.ContainsKey(endpointId)) throw new InvalidOperationException("Cet appareil est déjà sélectionné.");
            if (outputs.Count >= MaximumOutputs) throw new InvalidOperationException("Dix sorties maximum.");
            var buffer = new AdaptiveBuffer();
            buffer.SetVolume(volume); buffer.SetDelay(delayMs);
            outputs.Add(endpointId, buffer);
            return buffer;
        }
    }
    public bool TryGet(string endpointId, out AdaptiveBuffer? buffer)
    {
        lock(gate) return outputs.TryGetValue(endpointId,out buffer);
    }
    public bool Remove(string endpointId)
    {
        lock (gate)
        {
            if (!outputs.Remove(endpointId, out var buffer)) return false;
            buffer.Clear();
            return true;
        }
    }
    public void Enqueue(ReadOnlySpan<float> pcm, long ticks)
    {
        if (pcm.Length % 2 != 0) throw new ArgumentException("Stereo frames required", nameof(pcm));
        lock (gate) foreach (var buffer in outputs.Values) buffer.Push(pcm, ticks);
    }
    public void Clear()
    {
        lock (gate) { foreach (var buffer in outputs.Values) buffer.Clear(); outputs.Clear(); }
    }
}
