namespace DuoSound.Core;
/// <summary>The product uses exactly two distinct currently exposed outputs; the engine remains generalized.</summary>
public static class TwoHeadphoneRules
{
    public static bool CanStartDirect(IReadOnlyList<(string Id,bool Available)> outputs,string? defaultId)
    {
        return !string.IsNullOrWhiteSpace(defaultId) && outputs.Count==2 &&
            outputs.All(x=>x.Available && !string.IsNullOrWhiteSpace(x.Id)) &&
            !StringComparer.Ordinal.Equals(outputs[0].Id,outputs[1].Id) && outputs.Any(x=>x.Id==defaultId);
    }
    public static bool CanStart(IReadOnlyList<(string Id,bool Available)> outputs,string? source,bool sourceConfirmed)
    {
        return sourceConfirmed && !string.IsNullOrWhiteSpace(source) && outputs.Count==2 &&
            outputs.All(x=>x.Available && !string.IsNullOrWhiteSpace(x.Id) && x.Id!=source) &&
            !StringComparer.Ordinal.Equals(outputs[0].Id,outputs[1].Id);
    }
}
