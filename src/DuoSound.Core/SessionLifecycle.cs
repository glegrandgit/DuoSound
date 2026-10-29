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
        BeginMany(source,new[]{first,second},silent);
    }
    public void BeginMany(string source,IReadOnlyList<string> outputs,bool silent)
    {
        if(string.IsNullOrWhiteSpace(source) || !silent || outputs.Count is < 1 or > OutputGraph.MaximumOutputs ||
           outputs.Any(string.IsNullOrWhiteSpace) || outputs.Distinct(StringComparer.Ordinal).Count()!=outputs.Count || outputs.Contains(source))
            throw new InvalidOperationException("Choisissez une source distincte et entre une et dix sorties disponibles.");
        lock(gate) {
            if(phase is not (SessionPhase.Stopped or SessionPhase.Failed)) throw new InvalidOperationException("Une opération audio est déjà en cours.");
            ids=new[]{source}.Concat(outputs).ToArray();phase=SessionPhase.Starting;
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
    public void AddOutput(string id)
    {
        lock(gate) {
            if(phase!=SessionPhase.Sharing || ids.Contains(id) || ids.Length>OutputGraph.MaximumOutputs)
                throw new InvalidOperationException("Impossible d’ajouter cette sortie.");
            ids=ids.Append(id).ToArray();
        }
    }
    public void RemoveOutput(string id)
    {
        lock(gate) { if(ids.Length>0 && ids[0]!=id) ids=ids.Where(x=>x!=id).ToArray(); }
    }
    public void BeginStop() {lock(gate) phase=SessionPhase.Stopping;}
    public void FinishStop(bool failed=false) {lock(gate) {ids=Array.Empty<string>();phase=failed?SessionPhase.Failed:SessionPhase.Stopped;}}
}
