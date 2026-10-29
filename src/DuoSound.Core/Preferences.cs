using System.Text.Json;

namespace DuoSound.Core;
public sealed record EndpointChoice(string Id, string Name);
public sealed record OutputPreference(EndpointChoice Device, double Volume = .35, int DelayMs = 0);
public sealed record Preferences
{
    public EndpointChoice? First { get; init; }
    public EndpointChoice? Second { get; init; }
    public EndpointChoice? Source { get; init; }
    public double FirstVolume { get; init; } = .35;
    public double SecondVolume { get; init; } = .35;
    public int DelayMs { get; init; }
    public List<OutputPreference>? Outputs { get; init; }
    public string Appearance { get; init; } = "system";
    public string Language { get; init; } = "fr";
    public bool RememberOutputs { get; init; } = true;
    public bool MinimizeToTray { get; init; } = true;
    public double DefaultVolume { get; init; } = .35;
    public IReadOnlyList<OutputPreference> SavedOutputs()
    {
        if (Outputs is not null) return Outputs;
        var result = new List<OutputPreference>();
        if (First is not null) result.Add(new(First,FirstVolume,Math.Max(0,-DelayMs)));
        if (Second is not null && Second.Id!=First?.Id) result.Add(new(Second,SecondVolume,Math.Max(0,DelayMs)));
        return result;
    }
    public bool Onboarded { get; init; }
    public bool Dark { get; init; }
    public bool Startup { get; init; }
    public Preferences Sanitize() => this with {
        FirstVolume = double.IsFinite(FirstVolume) ? Math.Clamp(FirstVolume, 0, 1) : .35,
        SecondVolume = double.IsFinite(SecondVolume) ? Math.Clamp(SecondVolume, 0, 1) : .35,
        DelayMs = Math.Clamp(DelayMs, -400, 400),
        DefaultVolume = double.IsFinite(DefaultVolume) ? Math.Clamp(DefaultVolume,0,.5) : .35,
        Appearance = Appearance is "system" or "light" or "dark" ? Appearance : "system",
        Language = Language is "fr" or "en" ? Language : "fr",
        Outputs = Outputs?.Where(x=>x?.Device is not null && !string.IsNullOrWhiteSpace(x.Device.Id))
            .DistinctBy(x=>x.Device.Id,StringComparer.Ordinal).Take(OutputGraph.MaximumOutputs)
            .Select(x=>x with {Volume=double.IsFinite(x.Volume)?Math.Clamp(x.Volume,0,1):.35,DelayMs=Math.Clamp(x.DelayMs,0,400)}).ToList()
    };
}
public sealed class PreferenceStore(string path)
{
    public Preferences Load()
    {
        try { return (JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) ?? new()).Sanitize(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save(Preferences value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value.Sanitize(), new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, path, true);
    }
}
public static class RouteRules
{
    public static void Validate(string source, string first, string second, bool physicallySilent)
    {
        if (new[] { source, first, second }.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Sélectionnez la source et deux casques.");
        if (source == first || source == second || first == second)
            throw new InvalidOperationException("La source et les deux casques doivent être trois sorties différentes.");
        if (!physicallySilent)
            throw new InvalidOperationException("Confirmez que la sortie source est silencieuse matériellement.");
    }
    // A changed ID is suggested only when the friendly name matches uniquely. Never silently substitute.
    public static EndpointChoice? Resolve(EndpointChoice? saved, IEnumerable<EndpointChoice> active)
    {
        if (saved is null) return null;
        var choices = active.ToArray();
        return choices.FirstOrDefault(x => x.Id == saved.Id) ??
            (choices.Count(x => x.Name == saved.Name) == 1 ? choices.Single(x => x.Name == saved.Name) : null);
    }
}
