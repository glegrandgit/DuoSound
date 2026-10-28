using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using DuoSound.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace DuoSound.Desktop;

public sealed class AudioSession : IDisposable
{
    private WasapiLoopbackCapture? capture;
    private MMDevice? sourceDevice;
    private readonly DualOutputPipelines pipelines = new();
    private readonly object reports = new();
    private EndpointPlaybackWorker[] workers = Array.Empty<EndpointPlaybackWorker>();
    private EndpointPlaybackSnapshot[] last = Array.Empty<EndpointPlaybackSnapshot>();
    private string? sourceId, captureFormat;
    private int? captureSetupResult, sessionFailure;
    private string? failureType;
    private long capturePackets;
    private volatile bool stopping=true;
    public SessionLifecycle Lifecycle { get; } = new();
    public bool Running => Lifecycle.Phase==SessionPhase.Sharing;
    public event Action<Exception>? Faulted;
    public string[] ActiveIds => Lifecycle.ActiveIds;
    public void SetLevels(double first,double second,int delay) => pipelines.SetLevels(first,second,delay);
    public void Start(string source,string first,string second,bool silent)
    {
        RouteRules.Validate(source,first,second,silent);
        Stop();Lifecycle.Begin(source,first,second,silent);stopping=false;
        pipelines.Reset();Interlocked.Exchange(ref capturePackets,0);
        lock(reports) {sourceId=source;captureFormat=null;captureSetupResult=null;sessionFailure=null;failureType=null;last=Array.Empty<EndpointPlaybackSnapshot>();}
        try
        {
            // Capture owns its own client. Each render worker independently activates its selected ID.
            using var enumerator=new MMDeviceEnumerator();
            sourceDevice=enumerator.GetDevice(source);
            if(sourceDevice.State!=DeviceState.Active) throw new InvalidOperationException("La source n’est plus connectée.");
            capture=new WasapiLoopbackCapture(sourceDevice) {WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(AdaptiveBuffer.Rate,2)};
            lock(reports) captureFormat=capture.WaveFormat.ToString();
            capture.DataAvailable+=OnData;capture.RecordingStopped+=OnStopped;
            var outputs=new[] {
                new EndpointPlaybackWorker(first,pipelines.First,()=>new WasapiRenderEndpoint(first)),
                new EndpointPlaybackWorker(second,pipelines.Second,()=>new WasapiRenderEndpoint(second))
            };
            lock(reports) workers=outputs;
            foreach(var worker in outputs) {worker.Faulted+=OnWorkerFault;worker.Start();}
            // A prefill cannot satisfy Ready: both native Starts and post-start render calls must succeed.
            Task.WhenAll(outputs.Select(x=>x.Ready)).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            try {capture.StartRecording();lock(reports) captureSetupResult=0;}
            catch(Exception e) {lock(reports) captureSetupResult=e.HResult;throw;}
            Lifecycle.Complete();
        }
        catch(Exception error) {
            lock(reports) {sessionFailure=error.HResult;failureType=error.GetType().Name;}
            try {Stop();} catch(Exception cleanup) {throw new AggregateException("Start and cleanup failed",error,cleanup);}
            throw;
        }
    }
    private void OnData(object? sender,WaveInEventArgs e)
    {
        if(stopping)return;
        if(e.BytesRecorded%8!=0) {Faulted?.Invoke(new InvalidDataException("Capture frame alignment"));return;}
        var original=MemoryMarshal.Cast<byte,float>(e.Buffer.AsSpan(0,e.BytesRecorded));
        pipelines.Enqueue(original,Stopwatch.GetTimestamp());
        Interlocked.Increment(ref capturePackets);
    }
    private void OnWorkerFault(Exception e) {if(!stopping) Faulted?.Invoke(e);}
    private void OnStopped(object? sender,StoppedEventArgs e) {if(!stopping)Faulted?.Invoke(e.Exception??new IOException("Le flux audio a été interrompu."));}
    public string DiagnosticReport()
    {
        EndpointPlaybackSnapshot[] endpoints;string? source,format,type;int? setup,failed;
        lock(reports) {endpoints=workers.Length>0?workers.Select(x=>x.Snapshot()).ToArray():last;source=sourceId;format=captureFormat;setup=captureSetupResult;failed=sessionFailure;type=failureType;}
        return JsonSerializer.Serialize(new {
            Product="DuoSound",Version=typeof(AudioSession).Assembly.GetName().Version?.ToString(),
            Session=Lifecycle.Phase.ToString(),SourceEndpointId=source,CaptureFormat=format,
            CaptureSetupResult=setup is null?null:$"0x{setup:X8}",
            SessionFailureHResult=failed is null?null:$"0x{failed:X8}",FailureType=type,
            CaptureSetupScope="NAudio capture setup return; native capture Start HRESULT is not exposed",
            CapturePackets=Interlocked.Read(ref capturePackets),
            Endpoints=endpoints.Select((s,i)=>new {
                Slot=i+1,s.EndpointId,s.State,s.Stage,
                InitializationHResult=s.InitializationHResult is null?null:$"0x{s.InitializationHResult:X8}",
                StartHResult=s.StartHResult is null?null:$"0x{s.StartHResult:X8}",
                FailureHResult=s.FailureHResult is null?null:$"0x{s.FailureHResult:X8}",
                s.StreamFormat,s.MixFormat,s.NativeBufferFrames,s.SubmittedFrames,s.PostStartRenderRequests,
                NativeClockFrames=s.ClockFrames,s.WorkerThread,
                EnqueuedFrames=s.Buffer.WrittenFrames,ConsumedFrames=s.Buffer.ConsumedFrames,
                GeneratedPcmFrames=s.Buffer.RenderedFrames,RequestedFrames=s.Buffer.RequestedFrames,
                OccupancyFrames=s.Buffer.Frames,CapacityFrames=s.Buffer.Capacity,
                Underruns=s.Buffer.Underflows,Overruns=s.Buffer.Overflows,
                SoftwareGain=s.Buffer.CurrentGain,TargetGain=s.Buffer.TargetGain,s.Buffer.CorrectionPpm
            }),
            Scope="Counters and device identifiers only. No audio, device names, user names, paths, or audio fingerprints. Submitted/clock frames do not prove acoustic playback."
        },new JsonSerializerOptions {WriteIndented=true});
    }
    public void Stop()
    {
        stopping=true;Lifecycle.BeginStop();var errors=new List<Exception>();
        void Release(Action action) {try {action();}catch(Exception error){errors.Add(error);}}
        if(capture is not null) {
            capture.DataAvailable-=OnData;capture.RecordingStopped-=OnStopped;
            Release(capture.StopRecording);Release(capture.Dispose);capture=null;
        }
        EndpointPlaybackWorker[] outputs;lock(reports) outputs=workers;
        foreach(var worker in outputs) {worker.Faulted-=OnWorkerFault;Release(worker.Dispose);}
        lock(reports) {
            if(outputs.Length>0)last=outputs.Select(x=>x.Snapshot()).ToArray();
            workers=Array.Empty<EndpointPlaybackWorker>();
        }
        if(sourceDevice is not null) {Release(sourceDevice.Dispose);sourceDevice=null;}
        pipelines.First.Clear();pipelines.Second.Clear();
        Lifecycle.FinishStop(errors.Count>0);
        if(errors.Count>0)throw new AggregateException("Audio cleanup reported errors",errors);
    }
    public void Dispose()=>Stop();
}
