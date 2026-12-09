using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;
using MasterEvent.UI.Components;

namespace MasterEvent.UI;

public sealed class RollRequestWindow : MasterEventWindowBase
{
    private const int MaxBonus = 999;
    private static readonly string?[] Edges = [null, RollEdge.Advantage, RollEdge.Disadvantage];

    private readonly SessionManager session;
    private readonly SceneActions sceneActions;

    private readonly HashSet<string> recipients = [];
    private string? selectedStatId;
    private string statQuery = string.Empty;
    private int threshold;
    private bool thresholdInitialized;
    private int adjustment;
    private bool hidden;
    private string? edge;
    private int bonus;

    public RollRequestWindow(SessionManager session, SceneActions sceneActions)
        : base($"{Loc.Get("RollRequest.WindowTitle")}###MasterEventRollRequest",
            ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.session = session;
        this.sceneActions = sceneActions;
    }

    public void Open(PlayerData player) => OpenFor([player.Hash]);

    public void OpenForAll() => OpenFor(Eligible().Where(p => p.IsConnected).Select(p => p.Hash));

    private void OpenFor(IEnumerable<string> hashes)
    {
        recipients.Clear();
        recipients.UnionWith(hashes);

        if (!thresholdInitialized)
        {
            threshold = Math.Max(1, session.DiceMax / 2);
            thresholdInitialized = true;
        }

        var stats = Stats();
        if (stats.All(s => s.Id != selectedStatId))
            selectedStatId = stats.FirstOrDefault().Id;

        IsOpen = true;
        BringToFront();
    }

    private List<PlayerData> Eligible() =>
        session.PartyMembers.Where(p => !p.IsGm && !sceneActions.IsSceneGmOrSelf(p.Hash)).ToList();

    // Les stats du modèle : ce sont les mêmes pour tous. Sans modèle, celles du premier destinataire.
    private List<(string Id, string Name)> Stats()
    {
        if (session.ActiveTemplate?.StatDefinitions is { Count: > 0 } definitions)
            return definitions.Select(d => (d.Id, d.Name)).ToList();

        var first = session.PartyMembers.FirstOrDefault(p => recipients.Contains(p.Hash));
        return first?.Stats?.Select(s => (s.Id, s.Name)).ToList() ?? [];
    }

    private void DrawStatChoices(List<(string Id, string Name)> stats)
    {
        var query = string.Empty;
        var confirmed = false;
        if (stats.Count > VitalsControls.StatFilterThreshold)
        {
            if (ImGui.IsWindowAppearing())
            {
                statQuery = string.Empty;
                ImGui.SetKeyboardFocusHere();
            }
            SearchField.Draw("roll_request_stat_search", ref statQuery, Loc.Get("Models.StatsFilter"),
                ImGui.GetContentRegionAvail().X);
            query = statQuery.Trim();
            confirmed = query.Length > 0 && (ImGui.IsKeyPressed(ImGuiKey.Enter) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter));
        }

        var noStat = Loc.Get("Dice.NoStat");
        var shown = stats.Where(s => Matches(s.Name, query)).ToList();

        // Entrée prend la première stat trouvée : chercher puis valider se fait sans la souris.
        if (confirmed && shown.Count > 0)
        {
            selectedStatId = shown[0].Id;
            ImGui.CloseCurrentPopup();
            return;
        }

        var any = shown.Count > 0;
        if (Matches(noStat, query))
        {
            any = true;
            if (ImGui.Selectable(noStat, selectedStatId == null))
                selectedStatId = null;
        }
        foreach (var stat in shown)
        {
            if (ImGui.Selectable($"{stat.Name}##{stat.Id}", stat.Id == selectedStatId))
                selectedStatId = stat.Id;
        }
        if (!any)
            ImGui.TextColored(MasterEventTheme.TextDim, Loc.Get("Sheets.NoStatMatch"));
    }

    private static bool Matches(string name, string query) =>
        query.Length == 0 || SettingsCatalog.IndexOf(name, query, out _) >= 0;

    private readonly record struct Layout(float Label, float Field)
    {
        public float Width => Label + Field;
    }

    protected override void DrawContents()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var eligible = Eligible();
        recipients.RemoveWhere(hash => eligible.All(p => p.Hash != hash || !p.IsConnected));
        var chosen = eligible.Where(p => recipients.Contains(p.Hash)).ToList();

        var labelWidth = new[] { "RollRequest.Stat", "RollRequest.Threshold", "RollRequest.Adjustment", "RollRequest.Dice", "RollRequest.Bonus" }
            .Max(key => ImGui.CalcTextSize(Loc.Get(key)).X) + 14f * scale;
        // Les trois segments ont la même largeur : le plus long libellé fixe celle du champ, donc de la fenêtre.
        var edgeLabels = new[] { Loc.Get("RollRequest.EdgeNone"), Loc.Get("RollRequest.EdgeAdvantage"), Loc.Get("RollRequest.EdgeDisadvantage") };
        var segmentWidth = edgeLabels.Max(label => ImGui.CalcTextSize(label).X) + 20f * scale;
        var layout = new Layout(labelWidth, Math.Max(320f * scale - labelWidth, segmentWidth * edgeLabels.Length + 6f * scale));

        DrawRecipients(eligible, chosen, layout.Width);
        ImGuiHelpers.ScaledDummy(4f);
        DrawStatCombo(layout);

        // En mode cible, chacun vise sa propre valeur de stat : le MJ ne règle qu'un écart.
        var perPlayer = selectedStatId != null && session.ActiveTemplate is { StatResolution: StatResolution.Target };
        DrawTarget(chosen, perPlayer, layout);

        Label("RollRequest.Dice", layout.Label);
        edge = Edges[SegmentedControl.Draw("roll_request_edge", edgeLabels, Math.Max(0, Array.IndexOf(Edges, edge)), layout.Field)];

        // Face à un seuil fixé par le MJ en mode cible, un bonus ne changerait rien : l'ajustement le remplace.
        if (!perPlayer)
        {
            Label("RollRequest.Bonus", layout.Label);
            ImGui.SetNextItemWidth(layout.Field);
            if (ImGui.InputInt("##roll_request_bonus", ref bonus))
                bonus = Math.Clamp(bonus, -MaxBonus, MaxBonus);
        }

        ThemedCheckbox.Draw(Loc.Get("RollRequest.Hidden") + "##roll_request_hidden", ref hidden);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Loc.Get("RollRequest.HiddenHint"));

        ImGuiHelpers.ScaledDummy(6f);
        DrawActions(chosen, perPlayer, layout.Width);
    }

    private void DrawStatCombo(Layout layout)
    {
        var stats = Stats();
        var selected = stats.FirstOrDefault(s => s.Id == selectedStatId);
        if (selected.Id == null) selectedStatId = null;

        Label("RollRequest.Stat", layout.Label);
        ImGui.SetNextItemWidth(layout.Field);
        if (!ImGui.BeginCombo("##roll_request_stat", selected.Name ?? Loc.Get("Dice.NoStat"))) return;
        DrawStatChoices(stats);
        ImGui.EndCombo();
    }

    private void DrawTarget(List<PlayerData> chosen, bool perPlayer, Layout layout)
    {
        if (perPlayer)
        {
            Label("RollRequest.Adjustment", layout.Label);
            ImGui.SetNextItemWidth(layout.Field);
            if (ImGui.InputInt("##roll_request_adjust", ref adjustment))
                adjustment = Math.Clamp(adjustment, -MaxBonus, MaxBonus);
            Hint(chosen.Count == 1
                ? string.Format(Loc.Get("RollRequest.AdjustPreviewFmt"), chosen[0].Name, TargetOf(chosen[0]))
                : Loc.Get("RollRequest.HintAdjust"), layout.Width);
            return;
        }

        Label("RollRequest.Threshold", layout.Label);
        ImGui.SetNextItemWidth(layout.Field);
        ImGui.InputInt("##roll_request_threshold", ref threshold);
        Hint(Loc.Get(session.ActiveTemplate?.RollLowerIsBetter == true ? "RollRequest.HintLower" : "RollRequest.HintHigher"), layout.Width);
    }

    private void DrawActions(List<PlayerData> chosen, bool perPlayer, float width)
    {
        var connected = session.IsConnected;
        var send = Loc.Get("RollRequest.Send");
        var cancel = Loc.Get("Gm.Cancel");
        // L'action pleine occupe la ligne jusqu'au bord des champs, « Annuler » la termine : pas de vide à droite.
        var sendWidth = width - ImGui.GetCursorPosX() - ImGui.GetStyle().ItemSpacing.X - Buttons.TextWidth(cancel);
        using (ImRaii.Disabled(!connected || chosen.Count == 0))
        {
            if (Buttons.Primary(send + "##roll_request_send", Math.Max(sendWidth, Buttons.PrimaryWidth(send))))
                Send(chosen, perPlayer);
        }

        ImGui.SameLine();
        if (Buttons.Quiet(cancel + "##roll_request_cancel"))
            IsOpen = false;

        if (!connected)
            ImGui.TextColored(MasterEventTheme.TextDim, Loc.Get("RollRequest.Offline"));
    }

    private void Send(List<PlayerData> chosen, bool perPlayer)
    {
        var ask = new RollAsk(selectedStatId, perPlayer ? adjustment : threshold, hidden, edge,
            perPlayer ? 0 : bonus, perPlayer);
        if (!sceneActions.RequestRolls(chosen.Select(p => p.Hash).ToList(), ask).Ok) return;

        // Avantage et bonus tiennent à la situation : la demande suivante repart sans.
        edge = null;
        bonus = 0;
        IsOpen = false;
    }

    private int TargetOf(PlayerData player) =>
        (player.Stats?.FirstOrDefault(s => s.Id == selectedStatId)?.Modifier ?? 0) + player.TempModifier + adjustment;

    private void DrawRecipients(List<PlayerData> eligible, List<PlayerData> chosen, float width)
    {
        var title = chosen.Count switch
        {
            0 => Loc.Get("RollRequest.ForNone"),
            1 => string.Format(Loc.Get("RollRequest.For"), chosen[0].Name),
            _ => string.Format(Loc.Get("RollRequest.ForCount"), chosen.Count),
        };
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(chosen.Count == 0 ? MasterEventTheme.TextDim : MasterEventTheme.AccentText, title);

        var online = eligible.Where(p => p.IsConnected).ToList();
        if (online.Count > 1)
        {
            var everyone = chosen.Count == online.Count;
            var toggle = Loc.Get(everyone ? "RollRequest.None" : "RollRequest.All");
            ImGui.SameLine(width - Buttons.TextWidth(toggle));
            if (Buttons.Outlined(toggle + "##roll_request_all"))
            {
                recipients.Clear();
                if (!everyone) recipients.UnionWith(online.Select(p => p.Hash));
            }
        }

        if (eligible.Count <= 1) return;

        var column = 0;
        foreach (var player in eligible)
        {
            if (column == 1) ImGui.SameLine(width / 2f);
            var ticked = recipients.Contains(player.Hash);
            using (ImRaii.Disabled(!player.IsConnected))
            {
                var name = TextFit.Fit(player.Name, width / 2f - ImGui.GetFrameHeight() - 12f * ImGuiHelpers.GlobalScale);
                if (ThemedCheckbox.Draw($"{name}##roll_request_to_{player.Hash}", ref ticked))
                {
                    if (ticked) recipients.Add(player.Hash);
                    else recipients.Remove(player.Hash);
                }
            }
            column = 1 - column;
        }
    }

    private static void Label(string key, float width)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(MasterEventTheme.TextSecondary, Loc.Get(key));
        ImGui.SameLine(width);
    }

    private static void Hint(string text, float width)
    {
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        ImGui.TextColored(MasterEventTheme.TextDim, text);
        ImGui.PopTextWrapPos();
    }
}
