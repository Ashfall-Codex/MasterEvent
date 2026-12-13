using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.RegularExpressions;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;

namespace MasterEvent.UI.Components;

public static partial class DiceControls
{
    // Marge intérieure d'une tuile : le texte ne doit jamais toucher le bord arrondi.
    private const float TileTextPadding = 6f;

    // En dessous de ce facteur, réduire davantage rendrait le libellé illisible : on tronque.
    private const float MinTextScale = 0.72f;

    private static string rollStatFilter = string.Empty;
    public static string FormatStatChoice(StatValue stat)
        => $"{stat.Name}  {StatDisplay.Stat(stat.Modifier)}";
    public static void DrawRollStatMenu(IVitalEntity entity, string id, Action<string?> onRoll, bool withHeader = false)
        => DrawRollStatMenu(entity.Stats ?? [], id, onRoll, withHeader);

    // Une fiche de joueur n'est pas un IVitalEntity : ses stats passent directement. withNoStat à faux
    // quand l'hôte propose déjà un jet sans stat.
    public static void DrawRollStatMenu(IReadOnlyList<StatValue> stats, string id, Action<string?> onRoll,
        bool withHeader = false, bool withNoStat = true)
    {
        if (withHeader)
        {
            ImGui.TextColored(MasterEventTheme.AccentColor, Loc.Get("Dice.SelectStat"));
            ImGui.Separator();
        }

        if (stats.Count > VitalsControls.StatFilterThreshold)
        {
            ImGui.SetNextItemWidth(200f * ImGuiHelpers.GlobalScale);
            ImGui.InputTextWithHint($"##roll_filter_{id}", Loc.Get("Models.StatsFilter"), ref rollStatFilter, 64);
            ImGuiHelpers.ScaledDummy(2f);
        }

        if (withNoStat && ImGui.Selectable(Loc.Get("Dice.NoStat")))
            onRoll(null);

        foreach (var stat in VitalsControls.Filtered(stats, rollStatFilter))
            if (ImGui.Selectable(FormatStatChoice(stat)))
                onRoll(stat.Id);
    }

    public static void DrawLastRollInline(IVitalEntity entity)
    {
        if (entity.LastRollResult <= 0) return;

        ImGui.SameLine();
        using (Plugin.PluginInterface.UiBuilder.IconFontFixedWidthHandle.Push())
            ImGui.TextColored(MasterEventTheme.TextStrong, FontAwesomeIcon.Dice.ToIconString());
        ImGui.SameLine(0, 4f * ImGuiHelpers.GlobalScale);
        ImGui.TextColored(MasterEventTheme.TextStrong, $"{entity.LastRollResult} / {entity.LastRollMax}");
    }

    // Tuile cliquable d'un jet : le nom, l'abréviation entre parenthèses en dessous si le nom
    // en porte une (« Intimidation (Cha) »), puis le modificateur. Séparer l'abréviation
    // évite de tronquer ou de réduire les noms longs.
    public static void DrawDiceTile(string line1, string? line2, string id, float w, float h, Action onClick)
    {
        var rounding = 6f * ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, rounding);

        if (ImGui.Button("##" + id, new Vector2(w, h)))
            onClick();

        var btnMin = ImGui.GetItemRectMin();
        var dlst = ImGui.GetWindowDrawList();

        string? abbreviation = null;
        var name = line1;
        var split = AbbreviationRegex().Match(line1);
        if (split.Success)
        {
            name = split.Groups[1].Value;
            abbreviation = split.Groups[2].Value;
        }

        const float abbreviationFactor = 0.85f;
        const float modifierFactor = 1.1f;
        var fontSize = ImGui.GetFontSize();
        var gap = 2f * ImGuiHelpers.GlobalScale;

        var totalTextH = fontSize;
        if (abbreviation != null) totalTextH += gap + fontSize * abbreviationFactor;
        if (line2 != null) totalTextH += gap + fontSize * modifierFactor;

        var textY = btnMin.Y + (h - totalTextH) / 2f;
        var centerX = btnMin.X + w / 2f;
        var maxTextW = w - TileTextPadding * 2f * ImGuiHelpers.GlobalScale;

        DrawFittedText(dlst, name, centerX, textY, maxTextW, MasterEventTheme.TextStrong);
        textY += fontSize + gap;

        if (abbreviation != null)
        {
            DrawFittedText(dlst, abbreviation, centerX, textY, maxTextW, MasterEventTheme.TextDim, abbreviationFactor);
            textY += fontSize * abbreviationFactor + gap;
        }

        if (line2 != null)
            DrawFittedText(dlst, line2, centerX, textY, maxTextW, MasterEventTheme.TextSecondary, modifierFactor);

        ImGui.PopStyleVar();
    }

    [GeneratedRegex(@"^(.*?)\s*\(([^()]+)\)$")]
    private static partial Regex AbbreviationRegex();

    private static void DrawFittedText(ImDrawListPtr dl, string text, float centerX, float y,
        float maxWidth, Vector4 color, float sizeFactor = 1f)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return;

        var baseSize = ImGui.GetFontSize() * sizeFactor;
        var width = ImGui.CalcTextSize(text).X * sizeFactor;

        // La largeur d'un texte ImGui est proportionnelle à la taille de police : le facteur
        // de réduction se déduit donc directement, sans remesurer à chaque essai.
        var scale = width <= maxWidth ? 1f : Math.Max(MinTextScale, maxWidth / width);

        var shown = text;
        if (width * scale > maxWidth)
        {
            const string ellipsis = "...";
            while (shown.Length > 1 && ImGui.CalcTextSize(shown + ellipsis).X * sizeFactor * scale > maxWidth)
                shown = shown[..^1];
            shown += ellipsis;
            width = ImGui.CalcTextSize(shown).X * sizeFactor;
        }

        dl.AddText(ImGui.GetFont(), baseSize * scale,
            new Vector2(centerX - width * scale / 2f, y), ImGui.GetColorU32(color), shown);
    }

    private const float HistoryMaxHeight = 420f;
    private static readonly Vector4 SuccessColor = new(0.4f, 0.9f, 0.4f, 1f);
    private static readonly Vector4 FailureColor = new(0.9f, 0.4f, 0.4f, 1f);
    private static float historyContentHeight;

    public static bool DrawTabs(string id, ref int tab)
    {
        tab = SegmentedControl.Draw(id, [Loc.Get("Dice.Title"), Loc.Get("Dice.HistoryTab")], tab, ImGui.GetContentRegionAvail().X);
        ImGuiHelpers.ScaledDummy(4f);
        return tab == 0;
    }

    // Séparateur, titre et derniers jets.
    public static void DrawRollHistory(SessionManager session, int maxEntries)
    {
        ImGuiHelpers.ScaledDummy(4f);
        ImGui.Separator();
        ImGuiHelpers.ScaledDummy(4f);
        ImGui.TextColored(MasterEventTheme.AccentColor, Loc.Get("Dice.History"));
        ImGuiHelpers.ScaledDummy(2f);

        if (session.RollHistory.Count == 0)
        {
            ImGui.TextColored(MasterEventTheme.TextDim, Loc.Get("Dice.NoHistory"));
            return;
        }

        for (var i = 0; i < session.RollHistory.Count && i < maxEntries; i++)
            DrawRollRow(session.RollHistory[i], latest: i == 0);
    }

    public static void DrawRollHistoryTab(SessionManager session, int maxEntries)
    {
        var count = Math.Min(session.RollHistory.Count, maxEntries);
        if (count == 0)
        {
            historyContentHeight = 0f;
            ImGui.TextColored(MasterEventTheme.TextDim, Loc.Get("Dice.NoHistory"));
            return;
        }

        var estimate = count * (ImGui.GetTextLineHeight() * 2f + ImGui.GetStyle().ItemSpacing.Y * 2f + 3f * ImGuiHelpers.GlobalScale);
        var wanted = historyContentHeight > 0f ? historyContentHeight : estimate;
        if (ImGui.BeginChild("##roll_history_rows", new Vector2(0f, Math.Min(wanted, HistoryMaxHeight * ImGuiHelpers.GlobalScale))))
        {
            for (var i = 0; i < count; i++)
                DrawRollRow(session.RollHistory[i], latest: i == 0);
            historyContentHeight = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y;
        }
        ImGui.EndChild();

        ImGuiHelpers.ScaledDummy(4f);
        if (ImGui.SmallButton(Loc.Get("Dice.ClearHistory")))
            session.ClearRollHistory();
    }

    public static void DrawLastRoll(SessionManager session)
    {
        if (session.RollHistory.Count == 0) return;

        ImGuiHelpers.ScaledDummy(4f);
        ImGui.Separator();
        ImGuiHelpers.ScaledDummy(4f);
        DrawRollRow(session.RollHistory[0], latest: true);
    }

    private static void DrawRollRow(DiceResult roll, bool latest)
    {
        var spacing = ImGui.GetStyle().ItemSpacing;
        var startX = ImGui.GetCursorPosX();
        var width = ImGui.GetContentRegionAvail().X;

        string? verdict = null;
        var verdictColor = FailureColor;
        if (roll is { Target: { } target, Success: { } success })
        {
            verdict = string.Format(Loc.Get(success ? "Dice.Success" : "Dice.Failure"), target);
            if (success) verdictColor = SuccessColor;
        }

        var verdictWidth = verdict == null ? 0f : ImGui.CalcTextSize(verdict).X;
        var nameWidth = verdict == null ? width : width - verdictWidth - spacing.X;

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(spacing.X, ImGuiHelpers.GlobalScale));
        var name = TextFit.Clip(roll.RollerName, nameWidth, out var clipped);
        ImGui.TextColored(latest ? MasterEventTheme.TextStrong : MasterEventTheme.TextSecondary, name);
        if (clipped && ImGui.IsItemHovered()) ImGui.SetTooltip(roll.RollerName);
        if (verdict != null)
        {
            ImGui.SameLine(startX + width - verdictWidth);
            ImGui.TextColored(latest ? verdictColor : verdictColor with { W = 0.6f }, verdict);
        }
        ImGui.PopStyleVar();

        ImGui.PushTextWrapPos(startX + width);
        ImGui.TextColored(MasterEventTheme.TextDim, RollDetail(roll));
        ImGui.PopTextWrapPos();
        ImGuiHelpers.ScaledDummy(2f);
    }

    private static string RollDetail(DiceResult roll)
    {
        if (roll.IsFree)
            return FreeDice.Describe(roll.DiceFormula!, roll.Keep, roll.IndividualRolls, roll.TempModifier ?? 0, roll.Total);

        // Mode seuil (cible présente, total = dé brut) : la valeur est un seuil, pas un bonus.
        var isThreshold = roll.Target != null && roll.Total == roll.RawRoll;
        var rollModStr = isThreshold ? roll.Modifier.ToString() : StatDisplay.Signed(roll.Modifier);
        var statInfo = roll.StatName != null ? $" [{roll.StatName} {rollModStr}]" : "";
        var breakdown = roll.IndividualRolls is { Length: > 1 }
            ? string.Join(" + ", roll.IndividualRolls) + " = "
            : "";
        return $"{breakdown}{roll.RawRoll}/{roll.DiceMax}{statInfo} = {roll.Total}";
    }
}
