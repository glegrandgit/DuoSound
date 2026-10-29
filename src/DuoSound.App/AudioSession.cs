using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using DuoSound.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace DuoSound.Desktop;

public sealed record OutputRequest(string Id,double Volume,int DelayMs);
public sealed record OutputFailure(string Id,int HResult);
public sealed record StartResult(int Requested,int Started,IReadOnlyList<OutputFailure> Failures);
internal sealed record OutputHandle(string Id,AdaptiveBuffer Buffer,EndpointPlaybackWorker Worker);
public sealed record DeviceTestResult(bool? Heard,int? FailureHResult);

/// <summary>Session mutations are serialized by the window's lifecycle semaphore.
/// Capture and every output worker run independently. A failed output is isolated.</summary>
public sealed class AudioSession : IDisposable
{
    private ICaptureSource? capture;
    private readonly Func<string,ICaptureSource> captureFactory;
    private readonly Func<string,IRenderEndpoint> renderFactory;
    public AudioSession() : this(id=>new EndpointLoopbackCapture(id),id=>new WasapiRenderEndpoint(id)) { }
    public AudioSession(Func<string,ICaptureSource> captureFactory,Func<string,IRenderEndpoint> renderFactory)
    {this.captureFactory=captureFactory;this.renderFactory=renderFactory;}
    private readonly OutputGraph graph = new();
    private readonly object reports = new();
    private readonly Dictionary<string,OutputHandle> outputs = new(StringComparer.Ordinal);
    private readonly List<EndpointPlaybackSnapshot> last = new();
    private readonly Dictionary<string,DeviceTestResult> acousticTests = new(StringComparer.Ordinal);
    private string? sourceId,captureFormat;
    private string routeDescription="Endpoint loopback; dedicated physically silent source required";
    private int? captureSetupResult,sessionFailure;
    private string? failureType;
    private long capturePackets;
    private long sessionGeneration;
    public long SessionGeneration=>Interlocked.Read(ref sessionGeneration);
    private volatile bool stopping = true;
    public SessionLifecycle Lifecycle { get; } = new();
    public bool Running => Lifecycle.Phase==SessionPhase.Sharing;
    public string? SourceId { get { lock(reports) return sourceId; } }
    public string[] ActiveIds => Lifecycle.ActiveIds;
    public long CapturePackets => Interlocked.Read(ref capturePackets);
    public int ActiveOutputCount { get { lock(reports) return outputs.Count; } }
    public event Action<Exception>? Faulted;
    public event Action<string,Exception>? OutputFaulted;

    private OutputHandle Create(OutputRequest request)
    {
        var buffer=graph.Add(request.Id,request.Volume,request.DelayMs);
        var worker=new EndpointPlaybackWorker(request.Id,buffer,()=>renderFactory(request.Id));
        worker.Faulted+=error=>{if(!stopping)OutputFaulted?.Invoke(request.Id,error);};
        var handle=new OutputHandle(request.Id,buffer,worker);
        lock(reports) outputs.Add(request.Id,handle);
        try {worker.Start();return handle;}
        catch {lock(reports)outputs.Remove(request.Id);try {worker.Dispose();} finally {graph.Remove(request.Id);}throw;}
    }
    private void RemoveHandle(OutputHandle handle)
    {
        handle.Worker.Dispose();
        lock(reports) { last.Add(handle.Worker.Snapshot()); if(last.Count>20)last.RemoveAt(0);outputs.Remove(handle.Id); }
        graph.Remove(handle.Id);Lifecycle.RemoveOutput(handle.Id);
    }
    public StartResult Start(string source,IReadOnlyList<OutputRequest> requests,bool silent,bool directSource=false)
    {
        var ids=requests.Select(x=>x.Id).ToArray();
        if(ids.Length is <1 or >OutputGraph.MaximumOutputs || ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length || ids.Contains(source) || !silent || string.IsNullOrWhiteSpace(source))
            throw new InvalidOperationException("Sélectionnez une source distincte et de une à dix sorties.");
        Stop();Lifecycle.BeginMany(source,ids,silent);Interlocked.Increment(ref sessionGeneration);stopping=false;
        Interlocked.Exchange(ref capturePackets,0);
        lock(reports) {routeDescription=directSource?"Default output plays directly; loopback copy to distinct second output":"Endpoint loopback; dedicated physically silent source required";sourceId=source;captureFormat=null;captureSetupResult=null;sessionFailure=null;failureType=null;last.Clear();}
        try
        {
            capture=captureFactory(source);
            lock(reports) captureFormat=capture.WaveFormat.ToString();
            capture.DataAvailable+=OnData;capture.RecordingStopped+=OnStopped;
            var handles=new List<OutputHandle>();var failures=new List<OutputFailure>();
            foreach(var request in requests)
            {
                try {handles.Add(Create(request));}
                catch(Exception error) {failures.Add(new(request.Id,error.HResult)); if(graph.TryGet(request.Id,out _))graph.Remove(request.Id);Lifecycle.RemoveOutput(request.Id);}
            }
            // Deadlines run concurrently, so a device that cannot start does not delay all others serially.
            var results=Task.WhenAll(handles.Select(async handle=> {
                try {await handle.Worker.Ready.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);return (handle,(Exception?)null);}
                catch(Exception error) {return (handle,error);}
            })).GetAwaiter().GetResult();
            foreach(var (handle,error) in results) if(error is not null) {failures.Add(new(handle.Id,error.HResult));RemoveHandle(handle);}
            if(ActiveOutputCount==0)throw new InvalidOperationException("Aucune sortie n’a pu démarrer.");
            try {capture.StartRecording();lock(reports) captureSetupResult=0;}
            catch(Exception e) {lock(reports) captureSetupResult=e.HResult;throw;}
            Lifecycle.Complete();return new(ids.Length,ActiveOutputCount,failures);
        }
        catch(Exception error) {
            lock(reports) {sessionFailure=error.HResult;failureType=error.GetType().Name;}
            try {Stop();} catch(Exception cleanup) {throw new AggregateException("Start and cleanup failed",error,cleanup);}
            throw;
        }
    }
    public void AddOutput(OutputRequest request)
    {
        if(!Running || request.Id==SourceId) throw new InvalidOperationException("Cette sortie ne peut pas être ajoutée.");
        Lifecycle.AddOutput(request.Id);
        OutputHandle? handle=null;
        try {handle=Create(request);handle.Worker.Ready.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();}
        catch {if(handle is not null)RemoveHandle(handle);else {graph.Remove(request.Id);Lifecycle.RemoveOutput(request.Id);}throw;}
    }
    public void RemoveOutput(string id)
    {
        OutputHandle? handle;lock(reports) outputs.TryGetValue(id,out handle);
        if(handle is null)return;
        if(ActiveOutputCount==1) {Stop();return;}
        RemoveHandle(handle);
    }
    public void SetLevel(string id,double gain,int delayMs)
    {
        if(graph.TryGet(id,out var buffer) && buffer is not null) {buffer.SetVolume(gain);buffer.SetDelay(delayMs);}
    }
    public EndpointPlaybackSnapshot? Snapshot(string id)
    {
        lock(reports) return outputs.TryGetValue(id,out var output)?output.Worker.Snapshot():last.LastOrDefault(x=>x.EndpointId==id);
    }
    public void RecordTest(string id,bool? heard,int? failureHResult=null) {lock(reports) acousticTests[id]=new(heard,failureHResult);}
    private void OnData(object? sender,WaveInEventArgs e)
    {
        if(stopping)return;
        if(e.BytesRecorded%8!=0) {Faulted?.Invoke(new InvalidDataException("Capture frame alignment"));return;}
        graph.Enqueue(MemoryMarshal.Cast<byte,float>(e.Buffer.AsSpan(0,e.BytesRecorded)),Stopwatch.GetTimestamp());
        Interlocked.Increment(ref capturePackets);
    }
    private void OnStopped(object? sender,StoppedEventArgs e) {if(!stopping)Faulted?.Invoke(e.Exception??new IOException("Le flux audio a été interrompu."));}
    public string DiagnosticReport()
    {
        EndpointPlaybackSnapshot[] endpoints;string? source,format,type;int? setup,failed;DeviceTestResult?[] tests;
        lock(reports) {
            endpoints=outputs.Values.Select(x=>x.Worker.Snapshot()).Concat(last).ToArray();
            tests=endpoints.Select(x=>acousticTests.TryGetValue(x.EndpointId,out var test)?test:null).ToArray();
            source=sourceId;format=captureFormat;setup=captureSetupResult;failed=sessionFailure;type=failureType;
        }
        DeviceTestResult[] standaloneTests;lock(reports) standaloneTests=acousticTests.Values.ToArray();
        long packets=Interlocked.Read(ref capturePackets);
        return JsonSerializer.Serialize(new {
            Product="DuoSound",Version=typeof(AudioSession).Assembly.GetName().Version?.ToString(),
            Windows=RuntimeInformation.OSDescription,Architecture=RuntimeInformation.OSArchitecture.ToString(),
            Session=Lifecycle.Phase.ToString(),Routing=routeDescription,
            SourceConfigured=source is not null,CaptureFormat=format,
            CaptureSetupResult=setup is null?null:$"0x{setup:X8}",
            SessionFailureHResult=failed is null?null:$"0x{failed:X8}",FailureType=type,
            CaptureSetupScope="NAudio capture setup; native capture Start HRESULT unavailable",CapturePackets=packets,
            IndividualTests=standaloneTests.Select((test,i)=>new {Label=$"Test {i+1}",UserHeard=test.Heard,FailureHResult=test.FailureHResult is null?null:$"0x{test.FailureHResult:X8}"}),
            Endpoints=endpoints.Select((s,i)=>new {
                Slot=i+1,Label=$"Casque {i+1}",s.State,s.Stage,Assessment=DiagnosticAnalyzer.Assess(s,packets),
                UserHeardTest=tests[i]?.Heard,TestFailureHResult=tests[i]?.FailureHResult is int testHr?$"0x{testHr:X8}":null,
                InitializationHResult=s.InitializationHResult is null?null:$"0x{s.InitializationHResult:X8}",
                StartHResult=s.StartHResult is null?null:$"0x{s.StartHResult:X8}",
                FailureHResult=s.FailureHResult is null?null:$"0x{s.FailureHResult:X8}",
                s.StreamFormat,s.MixFormat,s.NativeBufferFrames,s.SubmittedFrames,s.PostStartRenderRequests,
                NativeClockFrames=s.ClockFrames,EnqueuedFrames=s.Buffer.WrittenFrames,ConsumedFrames=s.Buffer.ConsumedFrames,
                GeneratedPcmFrames=s.Buffer.RenderedFrames,OccupancyFrames=s.Buffer.Frames,CapacityFrames=s.Buffer.Capacity,
                Underruns=s.Buffer.Underflows,Overruns=s.Buffer.Overflows,SoftwareGain=s.Buffer.CurrentGain,
                TargetGain=s.Buffer.TargetGain,s.Buffer.CorrectionPpm
            }),
            Scope="Anonymized slot labels and counters. No audio, names, IDs, user names, paths or fingerprints. Submission does not prove hearing."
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
        OutputHandle[] handles;lock(reports) handles=outputs.Values.ToArray();
        foreach(var handle in handles)Release(()=>RemoveHandle(handle));
        graph.Clear();
        Lifecycle.FinishStop(errors.Count>0);
        if(errors.Count>0)throw new AggregateException("Audio cleanup reported errors",errors);
    }
    public void Dispose()=>Stop();
}
