using DuoSound.Core;
using DuoSound.Desktop;
using NAudio.Wave;
using Xunit;
namespace DuoSound.Windows.Tests;
public sealed class AudioSessionTests
{
    private sealed class FakeCapture : ICaptureSource
    {
        public WaveFormat WaveFormat=>WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
        public event EventHandler<WaveInEventArgs>? DataAvailable;
        public event EventHandler<StoppedEventArgs>? RecordingStopped;
        public bool Started,Disposed;
        public void StartRecording()=>Started=true;
        public void StopRecording(){Started=false;RecordingStopped?.Invoke(this,new StoppedEventArgs());}
        public void Dispose()=>Disposed=true;
        public void Emit(int frames)
        {
            var samples=Enumerable.Repeat(.3f,frames*2).ToArray();var bytes=new byte[samples.Length*4];
            Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);DataAvailable?.Invoke(this,new WaveInEventArgs(bytes,bytes.Length));
        }
    }
    private sealed class FakeRender : IRenderEndpoint
    {
        readonly SemaphoreSlim tick=new(0);readonly AutoResetEvent submitted=new(false);
        public readonly ManualResetEventSlim Started=new();
        public bool Fail,Running,Disposed;public float[] Last=Array.Empty<float>();
        public RenderEndpointInfo Initialize()=>new(0,"float stereo","mock mix",480);
        public int Start(){Started.Set();if(Fail)return unchecked((int)0x88890004);Running=true;return 0;}
        public void WaitForBuffer(CancellationToken c)=>tick.Wait(c);
        public int AvailableFrames=>480;
        public void Submit(float[] pcm,int frames){if(!Running)return;Last=pcm.AsSpan(0,frames*2).ToArray();submitted.Set();}
        public long? ClockFrames=>null;
        public void Step(){tick.Release();Assert.True(submitted.WaitOne(TimeSpan.FromSeconds(3)));}
        public void Stop(){Running=false;}
        public void Dispose(){Disposed=true;tick.Dispose();submitted.Dispose();}
    }
    [Fact] public async Task RealSessionIsolatesAFailedOutputAndSupportsAddingAndRemovingWhileRunning()
    {
        var capture=new FakeCapture();var devices=new Dictionary<string,FakeRender> {
            ["a"]=new(),["b"]=new(),["bad"]=new(){Fail=true},["added"]=new()
        };
        using var session=new AudioSession(_=>capture,id=>devices[id]);
        var start=Task.Run(()=>session.Start("source",new[]{new OutputRequest("a",.35,0),new OutputRequest("b",.35,0),new OutputRequest("bad",.35,0)},true));
        foreach(var name in new[]{"a","b","bad"})Assert.True(devices[name].Started.Wait(TimeSpan.FromSeconds(3)));
        devices["a"].Step();devices["b"].Step();
        var result=await start.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2,result.Started);Assert.Single(result.Failures);Assert.Equal("bad",result.Failures[0].Id);Assert.True(capture.Started);
        capture.Emit(12000);devices["a"].Step();devices["b"].Step();
        Assert.Equal(devices["a"].Last,devices["b"].Last);Assert.Contains(devices["b"].Last,x=>Math.Abs(x)>.001);
        var add=Task.Run(()=>session.AddOutput(new OutputRequest("added",.35,0)));
        Assert.True(devices["added"].Started.Wait(TimeSpan.FromSeconds(3)));devices["added"].Step();await add.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(3,session.ActiveOutputCount);session.RemoveOutput("b");Assert.Equal(2,session.ActiveOutputCount);
        capture.Emit(480);devices["a"].Step();Assert.True(session.Snapshot("a")!.Buffer.RenderedFrames>0);
        Assert.True(devices["b"].Disposed);Assert.True(session.Running);
        session.RecordTest("a",true);Assert.Contains("UserHeard",session.DiagnosticReport());
        session.Stop();Assert.True(capture.Disposed);Assert.Equal(0,session.ActiveOutputCount);Assert.False(session.Running);
    }
    [Fact] public async Task DirectSourceModeRendersOnlyTheOtherEndpointAndCopiesCapture()
    {
        var capture=new FakeCapture();var copy=new FakeRender();var requested=new List<string>();
        using var session=new AudioSession(_=>capture,id=>{requested.Add(id);return copy;});
        var start=Task.Run(()=>session.Start("direct",new[]{new OutputRequest("copy",.35,0)},true,directSource:true));
        Assert.True(copy.Started.Wait(TimeSpan.FromSeconds(3)));copy.Step();
        var result=await start.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1,result.Started);Assert.Equal(new[]{"copy"},requested);
        capture.Emit(12000);copy.Step();Assert.Contains(copy.Last,x=>Math.Abs(x)>.001);
        Assert.Contains("plays directly",session.DiagnosticReport());session.Stop();
    }
    [Fact] public void UnsafeSourceAndDuplicateOutputsAreRejectedBeforeAnyCapture()
    {
        bool created=false;using var session=new AudioSession(_=>{created=true;return new FakeCapture();},_=>new FakeRender());
        Assert.Throws<InvalidOperationException>(()=>session.Start("a",new[]{new OutputRequest("a",.3,0)},true));
        Assert.Throws<InvalidOperationException>(()=>session.Start("source",new[]{new OutputRequest("a",.3,0),new OutputRequest("a",.3,0)},true));
        Assert.False(created);
    }
}
