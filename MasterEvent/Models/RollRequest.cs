namespace MasterEvent.Models;

public static class RollEdge
{
    public const string Advantage = "adv";
    public const string Disadvantage = "dis";

    public static string? Normalize(string? edge) => edge is Advantage or Disadvantage ? edge : null;
}

/// Jet demandé par le MJ. StatId est nul pour un jet sans stat comme pour une stat absente de la
/// fiche : StatMissing distingue le second cas, où le MJ a nommé une stat que la fiche n'a pas.
/// Threshold nul : seuil caché, que le MJ seul connaît et tranche à la réception.
public sealed record RollRequest(string? StatId, string StatName, int? Threshold, bool StatMissing = false,
    string? Id = null, string? Edge = null, int Bonus = 0);

/// Ce que le MJ règle avant d'envoyer. PerPlayerTarget : Threshold s'ajoute alors à la valeur de la stat
/// de chacun, bonus ponctuel compris, comme le fait un jet sous la stat.
public sealed record RollAsk(string? StatId, int Threshold, bool Hidden = false, string? Edge = null, int Bonus = 0,
    bool PerPlayerTarget = false);
