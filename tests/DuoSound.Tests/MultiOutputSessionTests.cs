using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;
public class MultiOutputSessionTests
{
    private sealed class Endpoint : IRenderEndpoint
    {
        readonly SemaphoreSlim tick=new(0);readonly AutoResetEvent submitted=new(false);
        public bool Started;public int Frames;public float[] Last=Array.Empty<float>();public bool ThrowOnRender;
        public RenderEndpointInfo Initialize()=>new(0,"48000 Hz float stereo","mock",480);
        public int Start(){Started=true;return 0;}
        public void WaitForBuffer(CancellationToken c)=>tick.Wait(c);
        public int AvailableFrames=>480;
        public void Submit(float[] pcm,int frames)
        {
            if(!Started)return;
            if(ThrowOnRender)throw new InvalidOperationException("injected endpoint failure");
            Last=pcm.AsSpan(0,frames*2).ToArray();Frames+=frames;submitted.Set();
        }
        public long? ClockFrames=>Frames;
        public void Stop(){}
        public void Dispose(){tick.Dispose();submitted.Dispose();}
        public void Step(){tick.Release();Assert.True(submitted.WaitOne(TimeSpan.FromSeconds(3)));}
        public void TriggerFailure()=>tick.Release();
    }
    [Theory] [InlineData(1)] [InlineData(2)] [InlineData(5)] [InlineData(10)]
    public async Task RealWorkersFanOutIdenticalPcmToEachMockEndpoint(int count)
    {
        var graph=new OutputGraph();var transports=new List<Endpoint>();var workers=new List<EndpointPlaybackWorker>();
        try {
            for(int i=0;i<count;i++) {
                var endpoint=new Endpoint();transports.Add(endpoint);var id=$"endpoint-{i}";
                var worker=new EndpointPlaybackWorker(id,graph.Add(id),()=>endpoint);workers.Add(worker);worker.Start();
                endpoint.Step();await worker.Ready.WaitAsync(TimeSpan.FromSeconds(3));
            }
            graph.Enqueue(Enumerable.Repeat(.3f,18000).ToArray(),1);
            for(int block=0;block<40;block++) {
                graph.Enqueue(Enumerable.Repeat(.2f,960).ToArray(),block+2);
                for(int i=count-1;i>=0;i--)transports[i].Step();
                foreach(var endpoint in transports)Assert.Equal(transports[0].Last,endpoint.Last);
            }
            foreach(var (worker,endpoint) in workers.Zip(transports)) {
                Assert.True(worker.Snapshot().Buffer.RenderedFrames>0);Assert.True(endpoint.Frames>0);
                Assert.Contains(endpoint.Last,x=>Math.Abs(x)>.001);Assert.Equal(0,worker.Snapshot().Buffer.Underflows);
            }
        } finally {foreach(var worker in workers)worker.Dispose();}
    }
    [Fact] public async Task FailureInOneEndpointDoesNotStopOtherEndpoints()
    {
        var graph=new OutputGraph();var a=new Endpoint();var b=new Endpoint();
        using var first=new EndpointPlaybackWorker("a",graph.Add("a"),()=>a);
        using var second=new EndpointPlaybackWorker("b",graph.Add("b"),()=>b);
        first.Start();second.Start();a.Step();b.Step();await Task.WhenAll(first.Ready,second.Ready).WaitAsync(TimeSpan.FromSeconds(3));
        graph.Enqueue(Enumerable.Repeat(.3f,24000).ToArray(),1);a.Step();b.Step();
        var failed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        second.Faulted+=_=>failed.TrySetResult();b.ThrowOnRender=true;b.TriggerFailure();
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        second.Dispose();Assert.True(graph.Remove("b"));
        var before=a.Frames;graph.Enqueue(new float[2000],2);a.Step();
        Assert.True(a.Frames>before);Assert.Equal("Running",first.Snapshot().State);
        Assert.Equal(new[]{"a"},graph.EndpointIds);
    }
    [Fact] public void OneToTenDistinctOutputsAndSourceSeparationAreEnforced()
    {
        var s=new SessionLifecycle();s.BeginMany("source",Enumerable.Range(0,10).Select(i=>$"out-{i}").ToArray(),true);s.Complete();
        Assert.Equal(11,s.ActiveIds.Length);Assert.Throws<InvalidOperationException>(()=>s.AddOutput("out-10"));
        s.RemoveOutput("out-3");s.AddOutput("new");Assert.Contains("new",s.ActiveIds);
        s.BeginStop();s.FinishStop();
        Assert.Throws<InvalidOperationException>(()=>s.BeginMany("source",new[]{"source"},true));
        Assert.Throws<InvalidOperationException>(()=>s.BeginMany("source",new[]{"a","a"},true));
    }
    [Fact] public void OldPreferencesMigrateWithoutLosingSelectionsOrDelay()
    {
        var json="{\"First\":{\"Id\":\"a\",\"Name\":\"A\"},\"Second\":{\"Id\":\"b\",\"Name\":\"B\"},\"FirstVolume\":0.4,\"SecondVolume\":0.2,\"DelayMs\":-125,\"Dark\":true,\"Onboarded\":true}";
        var p=System.Text.Json.JsonSerializer.Deserialize<Preferences>(json)!.Sanitize();var migrated=p.SavedOutputs();
        Assert.Equal(2,migrated.Count);Assert.Equal("a",migrated[0].Device.Id);Assert.Equal(.4,migrated[0].Volume);
        Assert.Equal(125,migrated[0].DelayMs);Assert.Equal("b",migrated[1].Device.Id);Assert.Equal(.2,migrated[1].Volume);Assert.True(p.Onboarded);
    }
}
