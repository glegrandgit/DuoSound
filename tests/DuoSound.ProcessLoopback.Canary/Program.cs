using System.Diagnostics;
using System.Text.Json;
using NAudio.CoreAudioApi;
using NAudio.Wave;
// Experimental and separate from the delivered application. No PCM is copied or stored.
var result=new Dictionary<string,object?> {
    ["purpose"]="Experimental process-loopback activation only; not production routing",
    ["activation"]="NOT TESTED",["start"]="NOT TESTED",["exclusion_of_own_render"]="NOT TESTED",
    ["duplicate_sound_prevention"]="NOT TESTED",["physical_bluetooth"]="NOT TESTED",
    ["capture_packets"]=0,["error_type"]=null,["hresult"]=null
};
long packets=0;Exception? stopped=null;
try {
    await using var recorder=await new WasapiRecorderBuilder()
        .WithProcessLoopback((uint)Environment.ProcessId,ProcessLoopbackMode.ExcludeTargetProcessTree)
        .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000,2)).BuildAsync().WaitAsync(TimeSpan.FromSeconds(10));
    result["activation"]="PASS";
    recorder.DataAvailable+=(buffer,flags,devicePosition,qpcPosition)=>Interlocked.Increment(ref packets);
    recorder.RecordingStopped+=(_,args)=>stopped=args.Exception;
    recorder.StartRecording();
    var timer=Stopwatch.StartNew();
    while(recorder.CaptureState==CaptureState.Starting && timer.Elapsed<TimeSpan.FromSeconds(5))await Task.Delay(25);
    result["start"]=recorder.CaptureState==CaptureState.Capturing?"PASS":"FAIL";
    if(stopped is not null)throw stopped;
    await Task.Delay(500);
    if(stopped is not null || recorder.CaptureState!=CaptureState.Capturing) {result["start"]="FAIL";if(stopped is not null)throw stopped;}
    recorder.StopRecording();
    result["capture_packets"]=Interlocked.Read(ref packets);
} catch(Exception e) {result["error_type"]=e.GetType().Name;result["hresult"]=$"0x{e.HResult:X8}";if((string?)result["activation"]=="NOT TESTED")result["activation"]="FAIL";else if((string?)result["start"]=="NOT TESTED")result["start"]="FAIL";}
var path=args.Length>0?args[0]:"process-loopback-canary.json";
await File.WriteAllTextAsync(path,JsonSerializer.Serialize(result,new JsonSerializerOptions {WriteIndented=true}));
Console.WriteLine(JsonSerializer.Serialize(result));
