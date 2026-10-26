using DuoSound.Core;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
namespace DuoSound.Desktop;

public sealed record Endpoint(string Id, string Name, bool Active)
{
    public string Display => $"{Name} · {(Active ? "Sortie disponible, à vérifier" : "Sortie inactive")}";
    public EndpointChoice Choice => new(Id, Name);
}
public sealed class DeviceCatalog : IMMNotificationClient, IDisposable
{
    private readonly MMDeviceEnumerator enumerator = new();
    public event Action<string, bool>? Changed;
    public DeviceCatalog() => enumerator.RegisterEndpointNotificationCallback(this);
    public List<Endpoint> List()
    {
        var result = new List<Endpoint>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active | DeviceState.Unplugged | DeviceState.Disabled))
            using (device) result.Add(new(device.ID, device.FriendlyName, device.State == DeviceState.Active));
        return result.OrderByDescending(x => x.Active).ThenBy(x => x.Name).ToList();
    }
    public string? DefaultId()
    {
        try { using var d = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); return d.ID; }
        catch (System.Runtime.InteropServices.COMException) { return null; }
    }
    public void OnDeviceStateChanged(string id, DeviceState state) => Changed?.Invoke(id, true);
    public void OnDeviceAdded(string id) => Changed?.Invoke(id, false);
    public void OnDeviceRemoved(string id) => Changed?.Invoke(id, true);
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string id) { if(flow == DataFlow.Render) Changed?.Invoke("", true); }
    public void OnPropertyValueChanged(string id, PropertyKey key) => Changed?.Invoke(id, true);
    public void Dispose() { enumerator.UnregisterEndpointNotificationCallback(this); enumerator.Dispose(); }
}
