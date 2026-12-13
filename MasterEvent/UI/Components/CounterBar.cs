using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;

namespace MasterEvent.UI.Components;

public static class CounterBar
{
    // Compteur d'expérience d'un modèle v2 : il porte le rang du personnage.
    public static bool IsXp(CustomCounter counter)
        => ProgressionRules.Active is { Ranks.Count: > 0, XpCounterId: { } id } && id == counter.Id;

    // Le maximum suit le seuil du rang suivant, comme sur la fiche.
    public static void SyncXpMax(CustomCounter counter)
    {
        if (ProgressionRules.Active is { } rules) counter.Max = rules.XpMaxAt(counter.Value);
    }

    /// <param name="character">Compteur d'un personnage : celui d'expérience montre alors son rang.</param>
    public static void Draw(CustomCounter counter, float width, float height = 0, bool character = false)
    {
        // Même hauteur que la barre de vie : le texte tient dans la barre.
        if (height <= 0)
            height = 14f * ImGuiHelpers.GlobalScale;

        if (character && IsXp(counter))
        {
            DrawXp(counter, width, height);
            return;
        }

        var ratio = counter.Max > 0 ? counter.Value / (float)counter.Max : 0f;
        var min = Track(counter, width, height, ratio);
        Labels(min, width, height, counter.Name.Trim(), [$"{counter.Value} / {counter.Max}"]);
        ImGui.Dummy(new Vector2(width, height));
    }

    // Progression dans le rang en cours, du seuil atteint au suivant ; pleine au rang maximal.
    private static void DrawXp(CustomCounter counter, float width, float height)
    {
        var rules = ProgressionRules.Active!;
        var xp = Math.Max(0, counter.Value);
        var rank = rules.RankAt(xp);
        var next = rules.NextRankAt(xp);
        var floor = rank?.Xp ?? 0;
        var ratio = next == null ? 1f : (xp - floor) / (float)Math.Max(1, next.Xp - floor);
        var min = Track(counter, width, height, ratio);

        var rankName = rank?.Name.Trim() is { Length: > 0 } named ? named : counter.Name.Trim();
        var nextName = next?.Name.Trim() ?? string.Empty;
        string[] right = next == null
            ? [string.Format(Loc.Get("CounterBar.XpMaxRankFmt"), xp), string.Format(Loc.Get("SheetV2.XpFmt"), xp)]
            : [string.Format(Loc.Get("CounterBar.XpNextFmt"), xp, nextName, next.Xp), string.Format(Loc.Get("CounterBar.XpOfFmt"), xp, next.Xp)];
        Labels(min, width, height, rankName, right);

        ImGui.Dummy(new Vector2(width, height));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(next == null
                ? string.Format(Loc.Get("CounterBar.XpTooltipMaxFmt"), rankName, xp)
                : string.Format(Loc.Get("CounterBar.XpTooltipFmt"), rankName, xp, next.Xp - xp, nextName));
    }

    // Fond teinté de la couleur du compteur et liseré : la partie vide reste visible sur une carte sombre.
    private static Vector2 Track(CustomCounter counter, float width, float height, float ratio)
    {
        var min = ImGui.GetCursorScreenPos();
        var max = min + new Vector2(width, height);
        var dl = ImGui.GetWindowDrawList();
        var rounding = 3f * ImGuiHelpers.GlobalScale;
        var color = new Vector4(counter.ColorR, counter.ColorG, counter.ColorB, 1f);
        dl.AddRectFilled(min, max, ImGui.GetColorU32(new Vector4(color.X * 0.22f, color.Y * 0.22f, color.Z * 0.22f, 0.95f)), rounding);
        var fill = width * Math.Clamp(ratio, 0f, 1f);
        if (fill > 0f)
            dl.AddRectFilled(min, min + new Vector2(fill, height), ImGui.GetColorU32(color), rounding);
        dl.AddRect(min, max, ImGui.GetColorU32(color with { W = 0.55f }), rounding, ImDrawFlags.None, Math.Max(1f, ImGuiHelpers.GlobalScale));
        return min;
    }

    // Nom à gauche, valeur à droite : le texte ne chevauche plus la limite du remplissage. La première valeur
    // qui tient l'emporte ; sans place pour le nom, la valeur seule est centrée.
    private static void Labels(Vector2 min, float width, float height, string left, string[] right)
    {
        var pad = 8f * ImGuiHelpers.GlobalScale;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var y = min.Y + (height - ImGui.GetTextLineHeight()) / 2f;
        var value = right[^1];
        foreach (var candidate in right)
        {
            if (ImGui.CalcTextSize(candidate).X + spacing + ImGui.CalcTextSize(left).X <= width - pad * 2f)
            {
                value = candidate;
                break;
            }
        }

        var valueWidth = ImGui.CalcTextSize(value).X;
        var room = width - pad * 2f - spacing - valueWidth;
        if (left.Length == 0 || room < ImGui.CalcTextSize("Wwww").X)
        {
            Shadowed(new Vector2(min.X + (width - valueWidth) / 2f, y), value, MasterEventTheme.TextStrong);
            return;
        }

        Shadowed(new Vector2(min.X + pad, y), TextFit.Fit(left, room), MasterEventTheme.TextStrong);
        Shadowed(new Vector2(min.X + width - pad - valueWidth, y), value, MasterEventTheme.TextStrong);
    }

    // Une ombre discrète garde le texte lisible sur les couleurs claires.
    private static void Shadowed(Vector2 at, string text, Vector4 color)
    {
        var dl = ImGui.GetWindowDrawList();
        dl.AddText(at + new Vector2(1f, 1f) * ImGuiHelpers.GlobalScale, ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.65f)), text);
        dl.AddText(at, ImGui.GetColorU32(color), text);
    }
}
