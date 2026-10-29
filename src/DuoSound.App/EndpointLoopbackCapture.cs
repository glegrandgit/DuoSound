using DuoSound.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace DuoSound.Desktop;
public interface ICaptureSource : IDisposable
{
    WaveFormat WaveFormat { get; }
    event EventHandler<WaveInEventArgs>? DataAvailable;
    event EventHandler<StoppedEventArgs>? RecordingStopped;
    void StartRecording();
    void StopRecording();
}
/// <summary>Owns a loopback source endpoint and its capture client.</summary>
internal sealed class EndpointLoopbackCapture : ICaptureSource
{
    private readonly MMDevice device;
    private readonly WasapiLoopbackCapture capture;
    public EndpointLoopbackCapture(string id)
    {
        using var enumerator=new MMDeviceEnumerator();
        device=enumerator.GetDevice(id);
        try {
            if(device.State!=DeviceState.Active)throw new InvalidOperationException("La source n’est plus connectée.");
            capture=new WasapiLoopbackCapture(device){WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(AdaptiveBuffer.Rate,2)};
        } catch {device.Dispose();throw;}
    }
    public WaveFormat WaveFormat=>capture.WaveFormat;
    public event EventHandler<WaveInEventArgs>? DataAvailable {add=>capture.DataAvailable+=value;remove=>capture.DataAvailable-=value;}
    public event EventHandler<StoppedEventArgs>? RecordingStopped {add=>capture.RecordingStopped+=value;remove=>capture.RecordingStopped-=value;}
    public void StartRecording()=>capture.StartRecording();
    public void StopRecording()=>capture.StopRecording();
    public void Dispose(){try {capture.Dispose();}finally{device.Dispose();}}
}
