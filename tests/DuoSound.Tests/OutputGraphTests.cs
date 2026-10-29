using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;
public sealed class OutputGraphTests
{
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(5)] [InlineData(10)]
    public void EveryOutputReceivesEquivalentPcmWithIndependentCursors(int count)
    {
        var graph = new OutputGraph();
        var outputs = Enumerable.Range(0,count).Select(i => graph.Add($"endpoint-{i}")).ToArray();
        var input = new float[24000];
        for (var i=0;i<input.Length;i+=2) { input[i]=.4f; input[i+1]=-.4f; }
        graph.Enqueue(input, 42);
        var result = new float[960]; outputs[0].Render(result);
        Assert.Contains(result, x => Math.Abs(x) > .001);
        foreach (var output in outputs.Skip(1))
        {
            Assert.Equal(12000, output.Stats.Frames);
            Assert.Equal(0, output.Stats.ConsumedFrames);
            var copy=new float[960]; output.Render(copy); Assert.Equal(result,copy);
            Assert.Equal(12000,output.Stats.WrittenFrames);
        }
    }
    [Fact] public void CapacityAndDuplicateIdsAreEnforced()
    {
        var graph=new OutputGraph();
        for(int i=0;i<10;i++)graph.Add($"endpoint-{i}");
        Assert.Throws<InvalidOperationException>(()=>graph.Add("endpoint-0"));
        Assert.Throws<InvalidOperationException>(()=>graph.Add("endpoint-10"));
        Assert.Equal(10,graph.EndpointIds.Count);
    }
    [Fact] public void RemovedOutputStopsReceivingAndNewOutputStartsEmpty()
    {
        var graph=new OutputGraph();var removed=graph.Add("old");var existing=graph.Add("existing");
        graph.Enqueue(new float[20000],1); Assert.True(graph.Remove("old"));
        var replacement=graph.Add("new");graph.Enqueue(new float[1000],2);
        Assert.Equal(0,removed.Stats.Frames);Assert.Equal(10500,existing.Stats.WrittenFrames);
        Assert.Equal(500,replacement.Stats.WrittenFrames);Assert.False(graph.Remove("missing"));
    }
    [Fact] public void FailureToAddNeverDamagesExistingOutputs()
    {
        var graph=new OutputGraph();var a=graph.Add("a");
        Assert.Throws<ArgumentOutOfRangeException>(()=>graph.Add("b",double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(()=>graph.Add("b",.3,401));
        graph.Enqueue(new float[20000],1);Assert.Equal(10000,a.Stats.WrittenFrames);
        Assert.Equal(new[]{"a"},graph.EndpointIds);
    }
    [Fact] public void ConcurrentMembershipAndCaptureRemainBounded()
    {
        var graph=new OutputGraph();var stable=graph.Add("stable");
        Parallel.Invoke(
            ()=>{for(int i=0;i<1000;i++)graph.Enqueue(new float[960],i);},
            ()=>{for(int i=0;i<1000;i++){graph.Add("transient");graph.Remove("transient");}});
        Assert.Equal(480000,stable.Stats.WrittenFrames);
        Assert.InRange(stable.Stats.Frames,0,stable.Stats.Capacity);
        Assert.Equal(new[]{"stable"},graph.EndpointIds);
    }
}
