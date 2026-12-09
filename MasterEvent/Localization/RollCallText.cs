using System.Collections.Generic;
using MasterEvent.Models;

namespace MasterEvent.Localization;

// Ce que le suivi d'une demande de jet affiche, commun à l'onglet Scène et au second écran.
public static class RollCallText
{
    public static string Title(RollCall call)
    {
        if (call.CommonThreshold is not { } threshold) return call.StatName;
        return string.Format(Loc.Get(call.Hidden ? "RollCall.TitleHiddenFmt" : "RollCall.TitleFmt"), call.StatName, threshold);
    }

    public static string Summary(RollCall call) => call.Answered == 0
        ? Loc.Get("RollCall.NoAnswer")
        : string.Format(Loc.Get("RollCall.SummaryFmt"), call.Succeeded, call.Answered);

    public static string Conditions(RollCall call)
    {
        var parts = new List<string>();
        if (call.Edge == RollEdge.Advantage) parts.Add(Loc.Get("RollRequest.EdgeAdvantage"));
        if (call.Edge == RollEdge.Disadvantage) parts.Add(Loc.Get("RollRequest.EdgeDisadvantage"));
        if (call.Bonus != 0) parts.Add(StatDisplay.Signed(call.Bonus));
        if (call.Hidden && call.CommonThreshold == null) parts.Add(Loc.Get("RollRequest.Hidden"));
        return string.Join(", ", parts);
    }

    // Sans seuil commun, chaque ligne rappelle celui qu'elle visait.
    public static string Entry(RollCall call, RollCallEntry entry) => entry.State switch
    {
        RollCallState.Answered => string.Format(Loc.Get(entry.Success == true ? "RollCall.SuccessFmt" : "RollCall.FailureFmt"),
            call.CommonThreshold == null ? $"{entry.Total} / {entry.Threshold}" : entry.Total.ToString()),
        RollCallState.Declined => Loc.Get("RollCall.Declined"),
        _ => Loc.Get("RollCall.Waiting"),
    };
}
