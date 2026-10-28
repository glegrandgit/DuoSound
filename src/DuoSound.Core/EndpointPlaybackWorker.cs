namespace DuoSound.Core;

public sealed record RenderEndpointInfo(int InitializationHResult, string StreamFormat, string MixFormat, int BufferFrames);
public interface IRenderEndpoint : IDisposable
{
    int? InitializationHResult => null;
    RenderEndpointInfo Initialize();
    int Start();
    void WaitForBuffer(CancellationToken cancellation);
    int AvailableFrames { get; }
    void Submit(float[] stereo, int frames);
    long? ClockFrames { get; }
    void Stop();
}
public sealed record EndpointPlaybackSnapshot(string EndpointId, string State, string Stage,
    int? InitializationHResult, int? StartHResult, int? FailureHResult,
    string? StreamFormat, string? MixFormat, int NativeBufferFrames,
    long SubmittedFrames, long PostStartRenderRequests, long? ClockFrames, int WorkerThread,
    BufferStats Buffer);

/// <summary>One endpoint, one transport, one queue, one timing domain, one worker.
/// Readiness is acknowledged only AFTER native Start and a subsequent render submission.</summary>
public sealed class EndpointPlaybackWorker : IDisposable
{
    private readonly string endpointId;
    private readonly AdaptiveBuffer buffer;
    private readonly Func<IRenderEndpoint> create;
    private readonly CancellationTokenSource cancel = new();
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object metrics = new();
    private Thread? thread;
    private string state = "NotStarted", stage = "NotStarted";
    private int? initResult, startResult, failure;
    private RenderEndpointInfo? info;
    private long submitted, requests;
    private long? clock;
    private int workerThread, disposed;
    public event Action<Exception>? Faulted;
    public Task Ready => ready.Task;
    public EndpointPlaybackWorker(string endpointId, AdaptiveBuffer buffer, Func<IRenderEndpoint> create)
    { this.endpointId=endpointId;this.buffer=buffer;this.create=create; }
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
        if(thread is not null) throw new InvalidOperationException("Worker already started");
        thread=new Thread(Run) { IsBackground=true, Name="DuoSound WASAPI render" };
        if(OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }
    private void Stage(string value) {lock(metrics) {stage=value;state=value;}}
    private void Run()
    {
        IRenderEndpoint? endpoint=null;bool started=false;
        lock(metrics) workerThread=Environment.CurrentManagedThreadId;
        try
        {
            Stage("Initialize");endpoint=create();
            var description=endpoint.Initialize();
            lock(metrics) {info=description;initResult=description.InitializationHResult;}
            if(description.InitializationHResult<0) System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(description.InitializationHResult);
            if(description.BufferFrames is < 1 or > AdaptiveBuffer.Rate*2) throw new InvalidOperationException("Invalid endpoint buffer size");
            var pcm=new float[description.BufferFrames*2];
            Stage("Prefill");endpoint.Submit(pcm,description.BufferFrames);
            lock(metrics) submitted+=description.BufferFrames;
            cancel.Token.ThrowIfCancellationRequested();
            Stage("Start");int hr=endpoint.Start();
            lock(metrics) startResult=hr;
            if(hr<0) System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
            started=true;Stage("StartedAwaitingRender");
            while(!cancel.IsCancellationRequested)
            {
                endpoint.WaitForBuffer(cancel.Token);
                cancel.Token.ThrowIfCancellationRequested();
                int frames=endpoint.AvailableFrames;
                if(frames<0 || frames>description.BufferFrames) throw new InvalidOperationException("Invalid endpoint padding");
                if(frames==0) continue;
                buffer.Render(pcm.AsSpan(0,frames*2));
                endpoint.Submit(pcm,frames);
                var position=endpoint.ClockFrames;
                lock(metrics) {submitted+=frames;requests++;clock=position;stage="Render";state="Running";}
                ready.TrySetResult();
            }
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested) {ready.TrySetCanceled(cancel.Token);}
        catch(Exception error)
        {
            lock(metrics)
            {
                failure=error.HResult;
                if(stage=="Initialize" && initResult is null) initResult=endpoint?.InitializationHResult;
                if(stage=="Start") startResult=error.HResult;
                state="Failed";
            }
            ready.TrySetException(error);
            if(!cancel.IsCancellationRequested) Faulted?.Invoke(error);
        }
        finally
        {
            try {if(started) endpoint?.Stop();}
            catch(Exception error) {lock(metrics) {failure=error.HResult;state="Failed";stage="Stop";}}
            finally
            {
                try {endpoint?.Dispose();}
                catch(Exception error) {lock(metrics) {failure=error.HResult;state="Failed";stage="Dispose";}}
            }
            lock(metrics) if(state!="Failed") state="Stopped";
            ready.TrySetCanceled();
        }
    }
    public EndpointPlaybackSnapshot Snapshot()
    {
        lock(metrics) return new(endpointId,state,stage,initResult,startResult,failure,
            info?.StreamFormat,info?.MixFormat,info?.BufferFrames ?? 0,submitted,requests,clock,workerThread,buffer.Stats);
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0) return;
        cancel.Cancel();
        if(thread is not null && thread!=Thread.CurrentThread) thread.Join();
        cancel.Dispose();
    }
}
