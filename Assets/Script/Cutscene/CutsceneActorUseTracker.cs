using System.Collections.Generic;

/// <summary>Records the final scripted use of each actor, including speaker-only lines.</summary>
public sealed class CutsceneActorUseTracker<T> where T : class
{
    private readonly Dictionary<T, int> lastUses = new Dictionary<T, int>();
    public IEnumerable<T> Actors => lastUses.Keys;
    public void Clear() => lastUses.Clear();
    public void AddUse(T actor, int step)
    {
        if (actor == null) return;
        if (!lastUses.TryGetValue(actor, out int last) || step > last) lastUses[actor] = step;
    }
    public List<T> FinishedAfter(int step)
    {
        var result = new List<T>();
        foreach (var pair in lastUses) if (pair.Value == step) result.Add(pair.Key);
        return result;
    }
}
