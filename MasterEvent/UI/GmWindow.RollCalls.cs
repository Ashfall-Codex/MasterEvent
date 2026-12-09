using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;
using MasterEvent.UI.Components;

namespace MasterEvent.UI;

// Suivi des demandes de jet envoyées d'ici : une carte par demande, en tête de la colonne Joueurs.
public partial class GmWindow
{
    private void DrawSceneRollCalls()
    {
        // Copie : fermer une carte retire sa demande en pleine itération.
        foreach (var call in session.RollCalls.ToList())
            DrawRollCallCard(call);
    }

    private void DrawRollCallCard(RollCall call)
    {
        var closed = false;
        LayoutControls.BeginCard(RollCallText.Title(call), FontAwesomeIcon.Dice, trailing: () =>
        {
            closed = Buttons.QuietIcon(FontAwesomeIcon.Times, "rollcall_close_" + call.Id, Loc.Get("RollCall.Close"));
        }, trailingWidth: Buttons.IconWidth(FontAwesomeIcon.Times));

        ImGui.TextColored(MasterEventTheme.TextSecondary, RollCallText.Summary(call));
        if (RollCallText.Conditions(call) is { Length: > 0 } conditions)
            ImGui.TextColored(MasterEventTheme.TextDim, conditions);

        foreach (var entry in call.Entries)
            DrawRollCallEntry(call, entry);

        DrawRollCallActions(call);
        LayoutControls.EndCard();

        if (closed) sceneActions.ActOnRollCall(call.Id, RollCallVerbs.Close);
    }

    private static void DrawRollCallEntry(RollCall call, RollCallEntry entry)
    {
        var state = RollCallText.Entry(call, entry);
        var color = entry.State switch
        {
            RollCallState.Answered => entry.Success == true ? MasterEventTheme.SuccessColor : MasterEventTheme.DangerColor,
            RollCallState.Declined => MasterEventTheme.TextDim,
            _ => MasterEventTheme.PendingColor,
        };

        var rowStart = ImGui.GetCursorPosX();
        var stateWidth = ImGui.CalcTextSize(state).X;
        var room = LayoutControls.CardContentWidth - stateWidth - ImGui.GetStyle().ItemSpacing.X;
        ImGui.TextColored(MasterEventTheme.TextStrong, TextFit.Fit(entry.Name, room));
        ImGui.SameLine(rowStart + LayoutControls.CardContentWidth - stateWidth);
        ImGui.TextColored(color, state);
    }

    private void DrawRollCallActions(RollCall call)
    {
        var verbs = RollCallVerbs.For(session, call);
        if (verbs.Count == 0) return;

        ImGuiHelpers.ScaledDummy(1f);
        for (var i = 0; i < verbs.Count; i++)
        {
            var label = Loc.Get(RollCallVerbs.LabelKey(verbs[i]));
            if (i > 0)
            {
                ImGui.SameLine();
                if (LayoutControls.RemainingCardWidth < Buttons.TextWidth(label)) ImGui.NewLine();
            }
            if (Buttons.Quiet($"{label}##rollcall_{verbs[i]}_{call.Id}"))
                sceneActions.ActOnRollCall(call.Id, verbs[i]);
        }
    }
}
