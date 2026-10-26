using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;
public class AudioTests
{
    [Fact] public void StartupAndSilenceAreSilent()
    {
        var b = new AdaptiveBuffer(); var output = new float[960]; b.Render(output);
        Assert.All(output, x => Assert.Equal(0, x));
        b.Push(new float[24000], 42); b.Render(output);
        Assert.All(output, x => Assert.Equal(0, x)); Assert.Equal(42, b.Stats.LastCaptureTicks);
    }
    [Fact] public void CapacityNeverGrowsAndOverflowIsCounted()
    {
        var b = new AdaptiveBuffer(); b.Push(new float[48000 * 6], 1);
        Assert.Equal(96000, b.Stats.Frames); Assert.Equal(48000, b.Stats.Overflows);
    }
    [Fact] public void UnderflowReprimesAndClearsMemory()
    {
        var b = new AdaptiveBuffer(); b.Push(Enumerable.Repeat(.5f, 20000).ToArray(), 1);
        var output = new float[40000]; b.Render(output);
        Assert.True(b.Stats.Underflows > 0); b.Render(output);
        Assert.All(output, x => Assert.Equal(0, x)); b.Clear(); Assert.Equal(0, b.Stats.Frames);
    }
    [Fact] public void GainClampsInvalidSamplesAndSlews()
    {
        var b = new AdaptiveBuffer(); b.SetVolume(1);
        var input = Enumerable.Repeat(10f, 40000).ToArray(); input[0] = float.NaN; input[1] = float.PositiveInfinity;
        b.Push(input, 1); var output = new float[10000]; b.Render(output);
        Assert.All(output, x => Assert.True(float.IsFinite(x) && Math.Abs(x) <= 1));
        b.SetVolume(0); b.Render(output); Assert.True(Math.Abs(output[^1]) < .01);
    }
    [Fact] public void StereoAlignmentIsPreserved()
    {
        var b = new AdaptiveBuffer(); var input = new float[40000];
        for (int i=0;i<input.Length;i+=2) { input[i]=.8f;input[i+1]=-.8f; }
        b.Push(input, 1); var output = new float[2000]; b.Render(output);
        for(int i=0;i<output.Length;i+=2) Assert.Equal(output[i], -output[i+1]);
    }
    [Theory] [InlineData(-250)] [InlineData(250)] [InlineData(1000)] [InlineData(-1000)]
    public void TwoHoursOfClockDriftRemainBounded(int ppm)
    {
        var b = new AdaptiveBuffer(); var block = new float[962]; var output = new float[960];
        b.Push(new float[17760], 1); double fractional = 0; int low=96000, high=0;
        for (int tick=0; tick<720000; tick++)
        {
            fractional += 480 * (1 + ppm / 1e6); int n=(int)fractional; fractional-=n;
            b.Push(block.AsSpan(0,n*2), tick); b.Render(output);
            if(tick>10000) {low=Math.Min(low,b.Stats.Frames);high=Math.Max(high,b.Stats.Frames);}
        }
        Assert.Equal(0,b.Stats.Overflows); Assert.Equal(0,b.Stats.Underflows);
        Assert.InRange(low,7000,10000); Assert.InRange(high,7000,10000);
        Assert.InRange(b.Stats.CorrectionPpm,ppm-80,ppm+80);
    }
    [Fact] public void DelayAndVolumeBoundsAreEnforced()
    {
        var b=new AdaptiveBuffer(); Assert.Throws<ArgumentOutOfRangeException>(()=>b.SetDelay(401));
        Assert.Throws<ArgumentOutOfRangeException>(()=>b.SetVolume(double.NaN));
        Assert.Throws<ArgumentException>(()=>b.Push(new float[3],0));
        b.SetDelay(400);b.Push(new float[20000],1);var output=new float[960];b.Render(output);
        Assert.Equal(10000,b.Stats.Frames);
    }
    [Theory] [InlineData("a","a","b",true)] [InlineData("a","b","b",true)]
    [InlineData("a","b","a",true)] [InlineData("a","b","c",false)] [InlineData("","b","c",true)]
    public void UnsafeRoutesAreRejected(string a,string b,string c,bool silent) =>
        Assert.Throws<InvalidOperationException>(()=>RouteRules.Validate(a,b,c,silent));
    [Fact] public void SafeRouteIsAccepted() => RouteRules.Validate("a","b","c",true);
    [Fact] public void SettingsRoundTripAndCorruptionRecovery()
    {
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()); string path=Path.Combine(dir,"settings.json");
        try {
            var store=new PreferenceStore(path);Assert.Equal(.35,store.Load().FirstVolume);
            var p=new Preferences {First=new("a","Casque"),Onboarded=true,DelayMs=900,FirstVolume=2};
            store.Save(p);Assert.Equal(p.Sanitize(),store.Load());
            File.WriteAllText(path,"broken");Assert.False(store.Load().Onboarded);
        } finally {Directory.Delete(dir,true);}
    }
    [Fact] public void RepairedIdsRequireUniqueNames()
    {
        var old=new EndpointChoice("old","Casque");var list=new[]{new EndpointChoice("new","Casque")};
        Assert.Equal("new",RouteRules.Resolve(old,list)?.Id);
        Assert.Null(RouteRules.Resolve(old,list.Append(new("other","Casque"))));
    }
    [Fact] public void ProducerConsumerAreSafe()
    {
        var b=new AdaptiveBuffer();
        Parallel.Invoke(()=>{for(int i=0;i<10000;i++)b.Push(new float[960],i);},
            ()=>{var data=new float[960];for(int i=0;i<10000;i++)b.Render(data);});
        Assert.InRange(b.Stats.Frames,0,b.Stats.Capacity);
    }
}
