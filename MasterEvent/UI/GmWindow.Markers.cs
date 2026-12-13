using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using MasterEvent.Communication;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.UI.Components;

namespace MasterEvent.UI;

public sealed partial class GmWindow
{
    private int CountPlacedMarkers()
    {
        var count = 0;
        for (var i = 0; i < Constants.WaymarkCount; i++)
            if (session.CurrentMarkers.Markers[i].HasData) count++;
        return count;
    }

    private const string GmFreeRollId = "##gm_free_roll_popup";
    private int diceTab;

    // Jet libre du MJ. S'il joue un personnage, il lance avec sa fiche et sous son nom ; sinon c'est un
    // figurant ou un test hors décor, aux valeurs par défaut du modèle.
    private void DrawGmFreeRoll()
    {
        var me = session.PartyMembers.FirstOrDefault(p => p.Hash == session.LocalPlayerHash);
        var own = me is { Stats.Count: > 0 } && (!me.IsGm || session.GmIsPlayer) ? me : null;

        ImGui.TextColored(MasterEventTheme.AccentText, Loc.Get("Dice.GmFreeRoll"));
        if (own != null)
        {
            ImGui.SameLine();
            ImGui.TextColored(MasterEventTheme.TextDim, own.Name);
        }
        ImGuiHelpers.ScaledDummy(2f);

        var rollerName = Loc.Get("Gm.Title");
        var availWidth = ImGui.GetContentRegionAvail().X;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        const int columns = 3;
        var tileSize = (availWidth - spacing * (columns - 1)) / columns;
        var tileH = tileSize * 0.62f;

        DiceControls.DrawDiceTile(Loc.Get("Dice.NoStat"), null, "gm_roll_simple", tileSize, tileH, () =>
        {
            if (own != null) session.RollDiceForPlayer(own.Hash);
            else session.RollDiceRaw(rollerName, null, 0);
        });

        var stats = own?.Stats ?? (session.ActiveTemplate?.StatDefinitions ?? [])
            .Select(d => new StatValue { Id = d.Id, Name = d.Name, Modifier = d.DefaultValue })
            .ToList();
        var idx = 1;
        foreach (var stat in stats)
        {
            if (idx % columns != 0)
                ImGui.SameLine();

            DiceControls.DrawDiceTile(stat.Name, StatDisplay.Stat(stat.Modifier), "gm_roll_" + stat.Id, tileSize, tileH, () =>
            {
                if (own != null) session.RollDiceForPlayer(own.Hash, stat.Id);
                else session.RollDiceRaw(rollerName, [stat], 0, stat.Id);
            });
            idx++;
        }

        if (idx % columns != 0)
            ImGui.SameLine();
        DiceControls.DrawDiceTile(Loc.Get("Dice.Other"), null, "gm_roll_other", tileSize, tileH,
            () => FreeRollPopup.Open(GmFreeRollId));
        FreeRollPopup.Draw(GmFreeRollId, configuration, roll => session.RollFree(roll, asGm: own == null));
    }
}
