using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;
public class DiagnosticAssessmentTests
{
    private static EndpointPlaybackSnapshot Snapshot(string state="Running",string stage="Render",int? failure=null,BufferStats? buffer=null) =>
        new("test",state,stage,0,0,failure,"float","mix",480,480,1,0,1,
            buffer ?? new BufferStats(0,96000,0,0,0,0,0,0) {TargetGain=.35});
    [Fact] public void ASubmittedStreamDoesNotProveAcousticPlayback()
    {
        var b=new BufferStats(100,96000,1000,500,0,0,0,0){TargetGain=.35};
        var result=DiagnosticAnalyzer.Assess(Snapshot(buffer:b),1);
        Assert.Equal(DiagnosticCode.RenderSubmittedAwaitingUser,result.Code);Assert.False(result.AcousticPlaybackConfirmed);
    }
    [Fact] public void SilenceAloneIsNotClassifiedAsCaptureFailure()
    {
        var result=DiagnosticAnalyzer.Assess(Snapshot(),0);
        Assert.Equal(DiagnosticCode.InsufficientEvidence,result.Code);Assert.False(result.AcousticPlaybackConfirmed);
    }
    [Fact] public void NativeStartFailureIsNotAttributedToHardwareWithoutEvidence()
    {
        var result=DiagnosticAnalyzer.Assess(Snapshot("Failed","Start",unchecked((int)0x80004005)),2);
        Assert.Equal(DiagnosticCode.RenderStartFailed,result.Code);Assert.Equal("observé",result.Certainty);
    }
    [Fact] public void InvalidatedDeviceHasSpecificAction()
    {
        var result=DiagnosticAnalyzer.Assess(Snapshot("Failed","Render",unchecked((int)0x88890004)),1);
        Assert.Equal(DiagnosticCode.DeviceNotAvailable,result.Code);
    }
    [Fact] public void ZeroGainAndStarvationAreSeparated()
    {
        var muted=new BufferStats(0,96000,2000,0,0,0,0,0){TargetGain=0};
        var starved=new BufferStats(0,96000,2000,100,2,0,0,0){TargetGain=.5};
        Assert.Equal(DiagnosticCode.GainMuted,DiagnosticAnalyzer.Assess(Snapshot(buffer:muted),1).Code);
        Assert.Equal(DiagnosticCode.BufferStarvation,DiagnosticAnalyzer.Assess(Snapshot(buffer:starved),1).Code);
    }
}
