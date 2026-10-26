using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;
public class LifecycleTests
{
    [Fact] public void LossDuringStartIsRelevant()
    {
        var s=new SessionLifecycle();s.Begin("source","a","b",true);
        Assert.True(s.AffectedBy("b"));Assert.True(s.AffectedBy(""));Assert.False(s.AffectedBy("other"));
        Assert.Equal(SessionPhase.Starting,s.Phase);
    }
    [Fact] public void StopThenReconnectRequiresExplicitStart()
    {
        var s=new SessionLifecycle();s.Begin("source","a","b",true);s.Complete();
        Assert.Equal(SessionPhase.Sharing,s.Phase);Assert.True(s.AffectedBy("a"));
        s.BeginStop();s.FinishStop();Assert.Equal(SessionPhase.Stopped,s.Phase);Assert.Empty(s.ActiveIds);
        Assert.False(s.AffectedBy("a"));s.Begin("source","a","new-b",true);s.Complete();Assert.True(s.AffectedBy("new-b"));
    }
    [Fact] public void PartialFailureCanBeRetried()
    {
        var s=new SessionLifecycle();s.Begin("source","a","b",true);s.BeginStop();s.FinishStop(true);
        Assert.Equal(SessionPhase.Failed,s.Phase);Assert.Empty(s.ActiveIds);
        s.Begin("source","a","b",true);s.Complete();Assert.Equal(SessionPhase.Sharing,s.Phase);
    }
    [Fact] public void InvalidTransitionsCannotStartAudio()
    {
        var s=new SessionLifecycle();Assert.Throws<InvalidOperationException>(s.Complete);
        Assert.Throws<InvalidOperationException>(()=>s.Begin("a","a","b",true));Assert.Equal(SessionPhase.Stopped,s.Phase);
        s.Begin("source","a","b",true);Assert.Throws<InvalidOperationException>(()=>s.Begin("source","a","b",true));
    }
}
