using System.Runtime.InteropServices;
using DuoSound.Core;
using DuoSound.Desktop;
using Xunit;
namespace DuoSound.Windows.Tests;
public sealed class WasapiInteropTests
{
    [Fact] public async Task ActualCoreAudioRejectsUnknownEndpointAndDoesNotClaimStart()
    {
        // Real Windows COM activation and endpoint lookup; no virtual driver or audio hardware needed.
        // This is NOT a successful playback/integration test with physical endpoints.
        var missing="{0.0.0.00000000}.{00000000-0000-0000-0000-000000000000}";
        using var worker=new EndpointPlaybackWorker(missing,new AdaptiveBuffer(),()=>new WasapiRenderEndpoint(missing));
        worker.Start();
        var error=await Assert.ThrowsAsync<COMException>(()=>worker.Ready.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains(error.HResult,new[]{unchecked((int)0x80070490),unchecked((int)0x80070057)});
        var report=worker.Snapshot();
        Assert.Equal("Failed",report.State);Assert.Null(report.StartHResult);
        Assert.Null(report.InitializationHResult); // Lookup failed before IAudioClient.Initialize.
        Assert.Equal(error.HResult,report.FailureHResult);Assert.Equal(0,report.PostStartRenderRequests);
    }
}
