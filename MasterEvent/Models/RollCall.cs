using System.Collections.Generic;
using System.Linq;

namespace MasterEvent.Models;

public enum RollCallState { Waiting, Answered, Declined }

public sealed class RollCallEntry
{
    public required string Hash { get; init; }
    public required string Name { get; init; }
    public required int Threshold { get; init; }
    public RollCallState State { get; set; }
    public int Total { get; set; }
    public bool? Success { get; set; }
}

/// Une demande de jet suivie par celui qui l'a envoyée, un joueur par ligne.
public sealed class RollCall
{
    public required string Id { get; init; }
    public string? StatId { get; init; }
    public required string StatName { get; init; }
    public bool Hidden { get; init; }
    public string? Edge { get; init; }
    public int Bonus { get; init; }
    public bool Revealed { get; set; }
    public List<RollCallEntry> Entries { get; } = [];

    // Nul quand chacun vise son propre seuil.
    public int? CommonThreshold =>
        Entries.Count > 0 && Entries.All(e => e.Threshold == Entries[0].Threshold) ? Entries[0].Threshold : null;

    public int Answered => Entries.Count(e => e.State == RollCallState.Answered);
    public int Succeeded => Entries.Count(e => e is { State: RollCallState.Answered, Success: true });
    public int Unanswered => Entries.Count(e => e.State != RollCallState.Answered);
    public bool AnyWaiting => Entries.Any(e => e.State == RollCallState.Waiting);
}
