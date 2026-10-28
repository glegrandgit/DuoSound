using System.Runtime.InteropServices;
using DuoSound.Core;
using NAudio.Wave;
namespace DuoSound.Desktop;

/// <summary>Only the owning playback worker touches these COM clients and handles.
/// PreserveSig retains the actual Initialize/Start HRESULT rather than inferring it from a prefill.</summary>
internal sealed class WasapiRenderEndpoint(string endpointId) : IRenderEndpoint
{
    private IDeviceEnumerator? enumerator;
    private IDevice? device;
    private IClient? client;
    private IRender? render;
    private IClock? clock;
    private EventWaitHandle? bufferEvent;
    private WaitHandle[]? waits;
    private int capacity;
    public int? InitializationHResult { get; private set; }
    private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);
    public RenderEndpointInfo Initialize()
    {
        var type=Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"),true)!;
        enumerator=(IDeviceEnumerator)Activator.CreateInstance(type)!;
        Check(enumerator.GetDevice(endpointId,out var selected));device=selected;
        Check(device.GetState(out uint state));
        if(state!=1) throw new InvalidOperationException("La sortie n’est plus active dans Windows.");
        var iid=typeof(IClient).GUID;
        Check(device.Activate(ref iid,23,IntPtr.Zero,out var activated));client=(IClient)activated;
        Check(client.GetMixFormat(out var pointer));
        string mix;
        try {mix=WaveFormat.MarshalFromPtr(pointer).ToString();} finally {Marshal.FreeCoTaskMem(pointer);}
        var format=WaveFormat.CreateIeeeFloatWaveFormat(AdaptiveBuffer.Rate,2);
        var session=Guid.Empty;
        // EVENTCALLBACK | AUTOCONVERTPCM | SRC_DEFAULT_QUALITY. Conversion belongs to this client.
        int hr=client.Initialize(0,0x00040000u|0x80000000u|0x08000000u,1_000_000,0,format,ref session);
        InitializationHResult=hr;
        Check(hr);
        bufferEvent=new EventWaitHandle(false,EventResetMode.AutoReset);
        Check(client.SetEventHandle(bufferEvent.SafeWaitHandle.DangerousGetHandle()));
        Check(client.GetBufferSize(out uint size));capacity=checked((int)size);
        var renderId=typeof(IRender).GUID;
        Check(client.GetService(ref renderId,out var renderObject));render=(IRender)renderObject;
        var clockId=typeof(IClock).GUID;
        if(client.GetService(ref clockId,out var clockObject)>=0) clock=(IClock)clockObject;
        return new(hr,format.ToString(),mix,capacity);
    }
    public int Start() {int hr=client!.Start();Check(hr);return hr;}
    public void WaitForBuffer(CancellationToken cancellation)
    {
        waits ??= new WaitHandle[] {cancellation.WaitHandle,bufferEvent!};
        WaitHandle.WaitAny(waits,300);
        cancellation.ThrowIfCancellationRequested();
    }
    public int AvailableFrames {get {Check(client!.GetCurrentPadding(out uint padding));return capacity-checked((int)padding);}}
    public void Submit(float[] stereo,int frames)
    {
        Check(render!.GetBuffer(checked((uint)frames),out var destination));
        try {Marshal.Copy(stereo,0,destination,checked(frames*2));}
        catch {render.ReleaseBuffer((uint)frames,2);throw;}
        Check(render.ReleaseBuffer((uint)frames,0));
    }
    public long? ClockFrames
    {
        get {
            if(clock is null || clock.GetFrequency(out ulong frequency)<0 || frequency==0 || clock.GetPosition(out ulong position,out _)<0) return null;
            return (long)(position*(double)AdaptiveBuffer.Rate/frequency);
        }
    }
    public void Stop() {Check(client!.Stop());Check(client.Reset());}
    public void Dispose()
    {
        // All releases happen on the apartment that activated this endpoint, including partial setup.
        Release(clock);clock=null;Release(render);render=null;Release(client);client=null;
        Release(device);device=null;Release(enumerator);enumerator=null;bufferEvent?.Dispose();bufferEvent=null;
    }
    private static void Release(object? value) {if(value is not null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);}

    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice endpoint);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr callback);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr callback);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(int access,out IntPtr store);
        [PreserveSig] int GetId(out IntPtr id);
        [PreserveSig] int GetState(out uint state);
    }
    [ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClient
    {
        [PreserveSig] int Initialize(int mode,uint flags,long duration,long periodicity,[In] WaveFormat format,ref Guid session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int mode,[In] WaveFormat format,out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long normal,out long minimum);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)] out object service);
    }
    [ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IRender
    {
        [PreserveSig] int GetBuffer(uint frames,out IntPtr data);
        [PreserveSig] int ReleaseBuffer(uint frames,uint flags);
    }
    [ComImport,Guid("CD63314F-3FBA-4A1B-812C-EF96358728E7"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClock
    {
        [PreserveSig] int GetFrequency(out ulong frequency);
        [PreserveSig] int GetPosition(out ulong position,out ulong qpc);
        [PreserveSig] int GetCharacteristics(out uint characteristics);
    }
}
