using System.Collections.Generic;
using MasterEvent.Models;

namespace MasterEvent.Localization;

// Ce que le joueur lit d'une demande de jet, commun au bandeau de la vue joueur et au popup.
public static class RollRequestText
{
    public static string Banner(RollRequest request)
    {
        var noStat = request.StatId == null && !request.StatMissing;
        if (request.Threshold is { } threshold)
            return noStat
                ? string.Format(Loc.Get("PlayerView.RollRequestNoStatFmt"), threshold)
                : string.Format(Loc.Get("RollRequest.Banner"), request.StatName, threshold);

        return noStat
            ? Loc.Get("PlayerView.RollRequestNoStatHidden")
            : string.Format(Loc.Get("RollRequest.BannerHidden"), request.StatName);
    }

    public static IEnumerable<string> Conditions(RollRequest request)
    {
        if (request.Edge == RollEdge.Advantage) yield return Loc.Get("RollRequest.Advantage");
        if (request.Edge == RollEdge.Disadvantage) yield return Loc.Get("RollRequest.Disadvantage");
        if (request.Bonus != 0)
            yield return string.Format(Loc.Get(request.Bonus > 0 ? "RollRequest.BonusFmt" : "RollRequest.MalusFmt"),
                StatDisplay.Signed(request.Bonus));
    }

    public static string Tile(RollRequest request) => request.Threshold is { } threshold
        ? string.Format(Loc.Get("PlayerView.RequestedTileFmt"), threshold)
        : Loc.Get("PlayerView.RequestedTile");
}
