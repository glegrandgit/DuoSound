using System.Runtime.InteropServices;
using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;

public sealed class DualOutputTests
{
    // This endpoint is a deterministic WASAPI boundary substitute. Tests exercise the SAME
    // EndpointPlaybackWorker, DualOutputPipelines and AdaptiveBuffer used by AudioSession.
    private sealed class MockEndpoint : IRenderEndpoint
    {
        private readonly SemaphoreSlim ticks = new(0);
        private readonly AutoResetEvent submitted = new(false);
        public readonly ManualResetEventSlim EnteredStart = new();
        public readonly ManualResetEventSlim AllowStart = new(true);
        public int InitializeHr, StartHr;
        public bool Started, Disposed, Stopped;
        public int Prefills, Frames;
        public float[] Last = Array.Empty<float>();
        public readonly List<int> Threads = new();
        public RenderEndpointInfo Initialize() {Threads.Add(Environment.CurrentManagedThreadId);return new(InitializeHr,"48000 Hz float stereo","mock mix",480);}
        public int Start() {Threads.Add(Environment.CurrentManagedThreadId);EnteredStart.Set();AllowStart.Wait();Started=StartHr>=0;return StartHr;}
        public void WaitForBuffer(CancellationToken cancellation)=>ticks.Wait(cancellation);
        public int AvailableFrames=>480;
        public void Submit(float[] stereo,int frames)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            if(!Started) {Prefills++;return;}
            Last=stereo.AsSpan(0,frames*2).ToArray();Frames+=frames;submitted.Set();
        }
        public long? ClockFrames=>Frames;
        public void RenderOnce() {ticks.Release();Assert.True(submitted.WaitOne(TimeSpan.FromSeconds(3)),"Worker did not render");}
        public void Stop() {Threads.Add(Environment.CurrentManagedThreadId);Stopped=true;}
        public void Dispose() {Disposed=true;submitted.Dispose();ticks.Dispose();}
    }
    private static float[] Signal(int frames,int phase=0)
    {
        var data=new float[frames*2];
        for(int i=0;i<frames;i++) {data[2*i]=(float)(.5*Math.Sin((i+phase)*2*Math.PI*440/48000));data[2*i+1]=-data[2*i];}
        return data;
    }
    private static async Task Ready(EndpointPlaybackWorker worker,MockEndpoint endpoint)
    {
        worker.Start();Assert.True(endpoint.EnteredStart.Wait(TimeSpan.FromSeconds(3)));
        endpoint.RenderOnce();await worker.Ready.WaitAsync(TimeSpan.FromSeconds(3));
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task BothEndpointsReceiveEquivalentPcmAndOrderDoesNotMatter(bool swapped)
    {
        var pipelines=new DualOutputPipelines();pipelines.SetLevels(.35,.35,0);
        var first=new MockEndpoint();var second=new MockEndpoint();
        using var a=new EndpointPlaybackWorker(swapped?"physical-B":"physical-A",pipelines.First,()=>first);
        using var b=new EndpointPlaybackWorker(swapped?"physical-A":"physical-B",pipelines.Second,()=>second);
        await Ready(a,first);await Ready(b,second);
        var original=Signal(8880);var unchanged=(float[])original.Clone();pipelines.Enqueue(original,1);
        Assert.Equal(unchanged,original);
        for(int tick=0;tick<200;tick++)
        {
            pipelines.Enqueue(Signal(480,tick*480),tick+2);
            // Alternate scheduling. Both queues must deliver equivalent original PCM content.
            if(tick%2==0) {first.RenderOnce();second.RenderOnce();} else {second.RenderOnce();first.RenderOnce();}
            Assert.Equal(first.Last,second.Last);
            Assert.Contains(second.Last,x=>Math.Abs(x)>.001);
        }
        var x=a.Snapshot();var y=b.Snapshot();
        Assert.True(x.Buffer.RenderedFrames>0 && y.Buffer.RenderedFrames>0);
        Assert.Equal(x.Buffer.WrittenFrames,y.Buffer.WrittenFrames);
        Assert.Equal(x.Buffer.ConsumedFrames,y.Buffer.ConsumedFrames);
        Assert.Equal(0,x.Buffer.Underflows);Assert.Equal(0,y.Buffer.Underflows);
        Assert.NotEqual(x.WorkerThread,y.WorkerThread);
        Assert.Single(first.Threads.Distinct());Assert.Single(second.Threads.Distinct());
    }
    [Fact] public async Task ConsumingFirstCannotDrainSecond()
    {
        var p=new DualOutputPipelines();var first=new MockEndpoint();var second=new MockEndpoint();
        using var a=new EndpointPlaybackWorker("a",p.First,()=>first);using var b=new EndpointPlaybackWorker("b",p.Second,()=>second);
        await Ready(a,first);await Ready(b,second);p.Enqueue(Signal(12000),1);
        for(int i=0;i<12;i++)first.RenderOnce();
        Assert.Equal(12000,p.Second.Stats.Frames);Assert.Equal(0,p.Second.Stats.ConsumedFrames);
        second.RenderOnce();Assert.Contains(second.Last,x=>Math.Abs(x)>.001);
        Assert.True(p.Second.Stats.ConsumedFrames>0);Assert.Equal(0,p.Second.Stats.Underflows);
    }
    [Theory] [InlineData(0,.7)] [InlineData(.7,.2)] [InlineData(.2,.7)]
    public async Task IndependentGainDoesNotMuteOtherOutput(double left,double right)
    {
        var p=new DualOutputPipelines();p.SetLevels(left,right,0);var first=new MockEndpoint();var second=new MockEndpoint();
        using var a=new EndpointPlaybackWorker("a",p.First,()=>first);using var b=new EndpointPlaybackWorker("b",p.Second,()=>second);
        await Ready(a,first);await Ready(b,second);p.Enqueue(Signal(12000),1);
        for(int i=0;i<10;i++) {first.RenderOnce();second.RenderOnce();}
        Assert.Contains(second.Last,x=>Math.Abs(x)>.001);
        if(left==0)Assert.All(first.Last,x=>Assert.Equal(0,x));
        Assert.InRange(a.Snapshot().Buffer.CurrentGain,Math.Max(0,left-.01),left+.01);
        Assert.InRange(b.Snapshot().Buffer.CurrentGain,right-.01,right+.01);
    }
    [Fact] public async Task PrefillCannotReportReadyBeforeNativeStartAndPostStartRender()
    {
        var endpoint=new MockEndpoint();endpoint.AllowStart.Reset();
        using var worker=new EndpointPlaybackWorker("second",new(),()=>endpoint);
        worker.Start();Assert.True(endpoint.EnteredStart.Wait(TimeSpan.FromSeconds(3)));
        Assert.Equal(1,endpoint.Prefills);Assert.False(worker.Ready.IsCompleted);
        Assert.Null(worker.Snapshot().StartHResult);
        endpoint.AllowStart.Set();
        Assert.False(worker.Ready.IsCompleted);endpoint.RenderOnce();
        await worker.Ready.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(0,worker.Snapshot().StartHResult);Assert.True(worker.Snapshot().PostStartRenderRequests>0);
    }
    [Fact] public async Task SecondNativeStartFailureIsNeverReportedAsReady()
    {
        var endpoint=new MockEndpoint {StartHr=unchecked((int)0x88890004)};
        using var worker=new EndpointPlaybackWorker("second",new(),()=>endpoint);
        worker.Start();var failure=await Assert.ThrowsAsync<COMException>(()=>worker.Ready.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(unchecked((int)0x88890004),failure.HResult);
        var s=worker.Snapshot();Assert.Equal("Failed",s.State);Assert.Equal(failure.HResult,s.StartHResult);
        Assert.Equal(0,s.PostStartRenderRequests);
    }
    [Fact] public async Task InitializationFailureKeepsStartNotAttempted()
    {
        var endpoint=new MockEndpoint {InitializeHr=unchecked((int)0x88890008)};
        using var worker=new EndpointPlaybackWorker("second",new(),()=>endpoint);
        worker.Start();await Assert.ThrowsAsync<COMException>(()=>worker.Ready.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Null(worker.Snapshot().StartHResult);Assert.Equal(0,endpoint.Prefills);
    }
    [Fact] public async Task StopRetainsDiagnosticsAndReleasesEachWorkerOnItsOwnThread()
    {
        var endpoint=new MockEndpoint();var worker=new EndpointPlaybackWorker("second",new(),()=>endpoint);
        await Ready(worker,endpoint);worker.Dispose();worker.Dispose();
        Assert.True(endpoint.Disposed && endpoint.Stopped);Assert.Single(endpoint.Threads.Distinct());
        Assert.Equal("Stopped",worker.Snapshot().State);Assert.Equal(0,worker.Snapshot().StartHResult);
        Assert.True(worker.Snapshot().SubmittedFrames>0);
    }
}
