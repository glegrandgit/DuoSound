using System.Diagnostics;
using System.Runtime.InteropServices;
using DuoSound.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace DuoSound.Desktop;

internal sealed class OutputProvider(AdaptiveBuffer buffer) : IWaveProvider
{
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(AdaptiveBuffer.Rate, 2);
    public readonly ManualResetEventSlim Requested = new();
    public int Read(byte[] bytes, int offset, int count)
    {
        int aligned = count - count % 8;
        buffer.Render(MemoryMarshal.Cast<byte,float>(bytes.AsSpan(offset,aligned)));
        bytes.AsSpan(offset+aligned,count-aligned).Clear(); Requested.Set(); return count;
    }
}
public sealed class AudioSession : IDisposable
{
    private WasapiLoopbackCapture? capture;
    private readonly List<WasapiOut> players = new();
    private readonly List<MMDevice> devices = new();
    private readonly List<OutputProvider> providers = new();
    private readonly AdaptiveBuffer[] buffers = {new(),new()};
    private volatile bool stopping = true;
    public SessionLifecycle Lifecycle { get; } = new();
    public bool Running => Lifecycle.Phase == SessionPhase.Sharing;
    public event Action<Exception>? Faulted;
    public string[] ActiveIds => Lifecycle.ActiveIds;
    public BufferStats[] Statistics => buffers.Select(x=>x.Stats).ToArray();
    public void SetLevels(double first, double second, int delay)
    {
        buffers[0].SetVolume(first); buffers[1].SetVolume(second);
        buffers[0].SetDelay(Math.Max(0,-delay)); buffers[1].SetDelay(Math.Max(0,delay));
    }
    // Lifecycle operations are serialized by the window. Never stop a WASAPI thread in its own callback.
    public void Start(string source, string first, string second, bool silent)
    {
        RouteRules.Validate(source,first,second,silent);
        Stop(); Lifecycle.Begin(source,first,second,silent); stopping = false;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach(string id in new[]{source,first,second})
            {
                var d=enumerator.GetDevice(id); devices.Add(d);
                if(d.State!=DeviceState.Active) throw new InvalidOperationException("Une sortie n’est plus connectée.");
            }
            capture = new WasapiLoopbackCapture(devices[0]) {
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(AdaptiveBuffer.Rate,2)
            };
            capture.DataAvailable += OnData;
            capture.RecordingStopped += OnStopped;
            for(int i=0;i<2;i++)
            {
                var provider=new OutputProvider(buffers[i]); providers.Add(provider);
                var player=new WasapiOut(devices[i+1],AudioClientShareMode.Shared,true,60);
                players.Add(player); player.PlaybackStopped += OnStopped;
                player.Init(provider); player.Play();
            }
            foreach(var provider in providers)
                if(!provider.Requested.Wait(TimeSpan.FromSeconds(3)))
                    throw new TimeoutException("La sortie audio ne répond pas.");
            capture.StartRecording();
            Lifecycle.Complete();
        }
        catch { Stop(); throw; }
    }
    private void OnData(object? sender, WaveInEventArgs e)
    {
        if(stopping) return;
        if(e.BytesRecorded % 8 != 0) { Faulted?.Invoke(new InvalidDataException("Capture frame alignment")); return; }
        var data=MemoryMarshal.Cast<byte,float>(e.Buffer.AsSpan(0,e.BytesRecorded));
        long ticks=Stopwatch.GetTimestamp();
        foreach(var buffer in buffers) buffer.Push(data,ticks);
    }
    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        if(!stopping) Faulted?.Invoke(e.Exception ?? new IOException("Le flux audio a été interrompu."));
    }
    public void Stop()
    {
        stopping=true; Lifecycle.BeginStop();
        var errors=new List<Exception>();
        void Release(Action action) {try {action();} catch(Exception e) {errors.Add(e);}}
        if(capture is not null)
        {
            capture.DataAvailable -= OnData; capture.RecordingStopped -= OnStopped;
            Release(capture.StopRecording); Release(capture.Dispose); capture=null;
        }
        foreach(var player in players) {player.PlaybackStopped-=OnStopped;Release(player.Dispose);}
        players.Clear();
        foreach(var provider in providers) Release(provider.Requested.Dispose); providers.Clear();
        foreach(var device in devices) Release(device.Dispose); devices.Clear();
        foreach(var buffer in buffers) buffer.Clear();
        Lifecycle.FinishStop(errors.Count>0);
        if(errors.Count>0) throw new AggregateException("Audio cleanup reported errors",errors);
    }

    public void Dispose() => Stop();
}
