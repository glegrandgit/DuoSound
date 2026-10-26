namespace DuoSound.Core;
public enum SessionPhase { Stopped, Starting, Sharing, Stopping, Failed }

/// <summary>Thread-safe observable route lifetime. Endpoint loss during startup is relevant too.</summary>
public sealed class SessionLifecycle
{
    private readonly object gate = new();
    private SessionPhase phase;
    private string[] ids = Array.Empty<string>();
    public SessionPhase Phase { get { lock(gate) return phase; } }
    public string[] ActiveIds { get { lock(gate) return (string[])ids.Clone(); } }
    public void Begin(string source,string first,string second,bool silent)
    {
        RouteRules.Validate(source,first,second,silent);
        lock(gate) {
            if(phase is not (SessionPhase.Stopped or SessionPhase.Failed)) throw new InvalidOperationException("Une opération audio est déjà en cours.");
            ids=new[]{source,first,second};phase=SessionPhase.Starting;
        }
    }
    public void Complete()
    {
        lock(gate) {
            if(phase!=SessionPhase.Starting) throw new InvalidOperationException("Invalid session transition");
            phase=SessionPhase.Sharing;
        }
    }
    public bool AffectedBy(string id)
    {
        lock(gate) return (phase is SessionPhase.Starting or SessionPhase.Sharing) && (id.Length==0 || ids.Contains(id));
    }
    public void BeginStop() {lock(gate) phase=SessionPhase.Stopping;}
    public void FinishStop(bool failed=false) {lock(gate) {ids=Array.Empty<string>();phase=failed?SessionPhase.Failed:SessionPhase.Stopped;}}
}
