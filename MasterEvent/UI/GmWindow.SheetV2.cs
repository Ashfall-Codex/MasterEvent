using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;
using MasterEvent.UI.Components;

namespace MasterEvent.UI;

// Fiche v2 : son modèle porte des règles de progression (Ashfall Connect). Classe, rôle, points et
// capacités se choisissent ici ; les totaux se calculent comme sur le portail, ils ne se saisissent plus.
public sealed partial class GmWindow
{
    private PlayerSheet? progressSheet;
    private Progression? progress;
    private bool progressHpFollow;
    private bool progressLegacyStale = true;
    private bool progressLegacyDone;
    private (Dictionary<string, int> Attributes, Dictionary<string, int> Skills)? progressLegacy;
    private HashSet<string> progressLegacyIds = [];
    private bool progressLegacyOpen;

    // Null pour une fiche v1. Relu à chaque fiche ouverte dans l'éditeur.
    private Progression? EditingProgress(PlayerSheet profile, EventTemplate? template)
    {
        if (ReferenceEquals(progressSheet, profile)) return progress;
        progressSheet = profile;
        progress = Progression.Of(profile, template);
        progressHpFollow = profile.Hp >= profile.HpMax;
        progressLegacyStale = true;
        progressLegacyDone = false;
        progressLegacyOpen = false;
        progressLegacyIds = progress == null ? [] : LegacyDuplicateIds(progress.Rules, profile.Stats);
        progress?.ApplyTotals(profile, progressHpFollow);
        return progress;
    }

    // Anciennes stats qui doublent une stat calculée (« Force », « Acrobaties (Dex) »).
    private static HashSet<string> LegacyDuplicateIds(ProgressionRules rules, IEnumerable<StatValue>? stats)
    {
        var generated = rules.GeneratedIds();
        var keys = rules.Generated().Select(g => ProgressionRules.LegacyKey(g.Name)).Where(k => k.Length > 0).ToHashSet();
        return (stats ?? []).Where(s => !generated.Contains(s.Id) && keys.Contains(ProgressionRules.LegacyKey(s.Name)))
            .Select(s => s.Id).ToHashSet();
    }

    // Choix et totaux écrits sur la fiche avant son enregistrement.
    private void WriteEditingProgress(PlayerSheet profile)
    {
        if (ReferenceEquals(progressSheet, profile)) progress?.WriteTo(profile, progressHpFollow);
    }

    private void ProgressChanged(PlayerSheet profile, Progression p)
    {
        editingDirty = true;
        progressLegacyStale = true;
        p.ApplyTotals(profile, progressHpFollow);
    }

    private void DrawProgressSheet(PlayerSheet profile, Progression p, EventTemplate template, bool mpOff, bool targetMode)
    {
        DrawProgressHeroCard(profile, p, template);
        DrawProgressCharacterCard(profile, p);
        var hpLocked = p.HpMax != null;
        if (!hpLocked || !mpOff) DrawSheetVitalsCard(profile, mpOff, hpLocked);
        DrawProgressAttributesCard(profile, p);
        if (p.Rules.Skills.Count > 0) DrawProgressSkillsCard(profile, p);
        DrawProgressAbilitiesCard(p);

        var generated = p.Rules.GeneratedIds();
        var others = profile.Stats?.Where(s => !generated.Contains(s.Id)).ToList() ?? [];
        var own = others.Where(s => !progressLegacyIds.Contains(s.Id)).ToList();
        if (own.Count > 0) DrawSheetStatsCard(own, targetMode, Loc.Get("SheetV2.OtherStats"));
        var legacy = others.Where(s => progressLegacyIds.Contains(s.Id)).ToList();
        if (legacy.Count > 0) DrawProgressLegacyStatsCard(legacy);
        var counters = profile.Counters?.Where(c => c.Id != p.Rules.XpCounterId).ToList() ?? [];
        if (counters.Count > 0) DrawSheetCountersCard(counters);
    }

    private static string RowName(string name, string fallbackKey) => name.Trim() is { Length: > 0 } n ? n : Loc.Get(fallbackKey);

    // ─── En-tête : rang, identité, expérience et valeurs calculées ───────────────────────

    private void DrawProgressHeroCard(PlayerSheet profile, Progression p, EventTemplate template)
    {
        LayoutControls.BeginCard(string.Empty, FontAwesomeIcon.User);
        var width = LayoutControls.CardContentWidth;

        if (p.Rank is { } rank && rank.Name.Trim().Length > 0)
        {
            Pill.Item(rank.Name.Trim(), MasterEventTheme.AccentText);
            ImGui.SameLine();
        }
        var identity = new[] { p.Origin.Trim(), p.Class?.Name.Trim(), p.Role?.Name.Trim() }
            .Where(s => !string.IsNullOrEmpty(s)).ToList();
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(identity.Count > 0 ? MasterEventTheme.TextStrong : MasterEventTheme.TextDim,
            identity.Count > 0 ? string.Join(" · ", identity) : Loc.Get("SheetV2.NoIdentity"));

        var origin = template.SourceVersion > 0
            ? string.Format(Loc.Get("SheetV2.TemplateRevisionFmt"), template.Name, template.SourceVersion)
            : string.Format(Loc.Get("SheetV2.TemplateFmt"), template.Name);
        ImGui.TextColored(MasterEventTheme.TextDim, TextFit.Fit(origin, width));

        if (p.Rules.Ranks.Count > 0) DrawProgressXpBar(p, width);

        var tiles = new List<(string Label, string Value, string? Detail)>();
        if (p.Rules.HasHp)
        {
            var detail = p.Role is { } role && p.HpMax is { } max
                ? string.Format(Loc.Get("SheetV2.HpDetailFmt"), role.BaseHp, max - role.BaseHp)
                : Loc.Get("SheetV2.PickRole");
            tiles.Add((VitalLabels.HpMax, profile.HpMax.ToString(), detail));
        }
        foreach (var c in p.Rules.Combat)
        {
            var detail = c.Base == ProgressionRules.ClassBase && p.Class == null
                ? Loc.Get("SheetV2.PickClass")
                : string.Format(Loc.Get("SheetV2.CombatBaseFmt"), p.CombatBase(c));
            tiles.Add((RowName(c.Name, "SheetV2.UnnamedValue"), StatDisplay.Signed(p.Combat(c)), detail));
        }
        if (tiles.Count > 0)
        {
            ImGuiHelpers.ScaledDummy(2f);
            DrawProgressTiles(tiles, width);
        }

        LayoutControls.EndCard();
    }

    private static void DrawProgressXpBar(Progression p, float width)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var floor = p.Rank?.Xp ?? 0;
        var next = p.NextRank;
        var ratio = next == null ? 1f : Math.Clamp((p.Xp - floor) / (float)Math.Max(1, next.Xp - floor), 0f, 1f);
        var height = 6f * scale;
        var pos = ImGui.GetCursorScreenPos();
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos, pos + new Vector2(width, height), ImGui.GetColorU32(MasterEventTheme.ThemeFrameBg), height / 2f);
        if (ratio > 0f)
            dl.AddRectFilled(pos, pos + new Vector2(width * ratio, height), ImGui.GetColorU32(MasterEventTheme.AccentColor), height / 2f);
        ImGui.Dummy(new Vector2(width, height));

        var left = string.Format(Loc.Get("SheetV2.XpFmt"), p.Xp);
        var right = next == null
            ? Loc.Get("SheetV2.MaxRank")
            : string.Format(Loc.Get("SheetV2.NextRankFmt"), RowName(next.Name, "SheetV2.UnnamedRank"), next.Xp);
        var rowX = ImGui.GetCursorPosX();
        ImGui.TextColored(MasterEventTheme.TextSecondary, left);
        ImGui.SameLine();
        ImGui.SetCursorPosX(rowX + Math.Max(ImGui.CalcTextSize(left).X + 8f * scale, width - ImGui.CalcTextSize(right).X));
        ImGui.TextColored(MasterEventTheme.TextDim, right);
    }

    // Tuiles d'une même largeur, jusqu'à quatre par ligne.
    private static void DrawProgressTiles(List<(string Label, string Value, string? Detail)> tiles, float width)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var columns = Math.Clamp((int)(width / (110f * scale)), 1, Math.Min(4, tiles.Count));
        var cellWidth = (width - spacing * (columns - 1)) / columns;
        var gridX = ImGui.GetCursorPosX();
        var padding = 6f * scale;
        var lineHeight = ImGui.GetTextLineHeight();
        var cellHeight = lineHeight * 3f + padding * 2f + 2f * scale;
        var dl = ImGui.GetWindowDrawList();

        for (var i = 0; i < tiles.Count; i++)
        {
            var (label, value, detail) = tiles[i];
            var column = i % columns;
            if (column > 0) ImGui.SameLine();
            ImGui.SetCursorPosX(gridX + column * (cellWidth + spacing));

            var min = ImGui.GetCursorScreenPos();
            dl.AddRectFilled(min, min + new Vector2(cellWidth, cellHeight), ImGui.GetColorU32(MasterEventTheme.ThemeFrameBg), 4f * scale);
            var room = cellWidth - padding * 2f;
            var at = min + new Vector2(padding, padding);
            dl.AddText(at, ImGui.GetColorU32(MasterEventTheme.TextSecondary), TextFit.Fit(label, room));
            dl.AddText(at + new Vector2(0f, lineHeight + 1f * scale), ImGui.GetColorU32(MasterEventTheme.TextStrong), value);
            if (!string.IsNullOrEmpty(detail))
                dl.AddText(at + new Vector2(0f, lineHeight * 2f + 2f * scale), ImGui.GetColorU32(MasterEventTheme.TextDim), TextFit.Fit(detail, room));
            ImGui.Dummy(new Vector2(cellWidth, cellHeight));
            if (ImGui.IsItemHovered() && (TextFit.Fit(label, room) != label || (detail != null && TextFit.Fit(detail, room) != detail)))
                ImGui.SetTooltip(detail == null ? label : $"{label}\n{detail}");
        }
    }

    // ─── Personnage : classe, rôle, origine, expérience ──────────────────────────────────

    private void DrawProgressCharacterCard(PlayerSheet profile, Progression p)
    {
        LayoutControls.BeginCard(Loc.Get("SheetV2.Character"), FontAwesomeIcon.IdCard);
        var width = LayoutControls.CardContentWidth;

        ImGui.TextColored(MasterEventTheme.TextSecondary, Loc.Get("SheetV2.Class"));
        ImGui.SetNextItemWidth(width);
        if (ImGui.BeginCombo("##ash_class", p.Class is { } cls ? RowName(cls.Name, "SheetV2.UnnamedClass") : Loc.Get("SheetV2.NoClass")))
        {
            if (ImGui.Selectable(Loc.Get("SheetV2.NoClass"), p.Class == null)) SetClass(profile, p, string.Empty);
            foreach (var c in p.Rules.Classes)
                if (ImGui.Selectable(RowName(c.Name, "SheetV2.UnnamedClass") + "##cls_" + c.Id, c.Id == p.ClassId)) SetClass(profile, p, c.Id);
            ImGui.EndCombo();
        }

        if (p.Rules.Roles.Count > 0)
        {
            var classRole = p.Rules.Roles.FirstOrDefault(r => r.Id == p.Class?.RoleId);
            var fallback = classRole != null
                ? string.Format(Loc.Get("SheetV2.RoleOfClassFmt"), RowName(classRole.Name, "SheetV2.UnnamedRole"))
                : Loc.Get("SheetV2.NoRole");
            var own = p.Rules.Roles.FirstOrDefault(r => r.Id == p.RoleId);
            ImGui.TextColored(MasterEventTheme.TextSecondary, Loc.Get("SheetV2.Role"));
            ImGui.SetNextItemWidth(width);
            if (ImGui.BeginCombo("##ash_role", own != null ? RowName(own.Name, "SheetV2.UnnamedRole") : fallback))
            {
                if (ImGui.Selectable(fallback + "##role_none", own == null))
                {
                    p.RoleId = string.Empty;
                    ProgressChanged(profile, p);
                }
                foreach (var r in p.Rules.Roles)
                {
                    if (!ImGui.Selectable(RowName(r.Name, "SheetV2.UnnamedRole") + "##role_" + r.Id, r.Id == p.RoleId)) continue;
                    p.RoleId = r.Id;
                    ProgressChanged(profile, p);
                }
                ImGui.EndCombo();
            }
        }

        ImGui.TextColored(MasterEventTheme.TextSecondary, Loc.Get("SheetV2.Origin"));
        ImGui.SetNextItemWidth(width);
        if (ImGui.InputTextWithHint("##ash_origin", Loc.Get("SheetV2.OriginHint"), ref p.Origin, Progression.OriginMax))
            ProgressChanged(profile, p);

        ImGui.TextColored(MasterEventTheme.TextSecondary, Loc.Get("SheetV2.Experience"));
        if (p.Rules.XpCounterId == null)
        {
            ImGui.TextColored(MasterEventTheme.TextDim, Loc.Get("SheetV2.NoXpCounter"));
        }
        else
        {
            ImGui.SetNextItemWidth(Math.Min(width, 160f * ImGuiHelpers.GlobalScale));
            var xp = p.Xp;
            if (ImGui.InputInt("##ash_xp", ref xp, 1, 10))
            {
                p.Xp = Math.Clamp(xp, 0, 1_000_000);
                ProgressChanged(profile, p);
            }
        }

        LayoutControls.EndCard();
    }

    private void SetClass(PlayerSheet profile, Progression p, string id)
    {
        p.ClassId = id;
        ProgressChanged(profile, p);
    }

    // ─── Points : attributs et compétences ───────────────────────────────────────────────

    private static void DrawPointsCount(int used, int available)
    {
        var text = string.Format(Loc.Get("SheetV2.PointsFmt"), used, available);
        var color = MasterEventTheme.TextSecondary;
        if (used > available)
        {
            text += " · " + Loc.Get("SheetV2.PointsOver");
            color = MasterEventTheme.DangerColor;
        }
        else if (used < available)
        {
            text += " · " + string.Format(Loc.Get("SheetV2.PointsLeftFmt"), available - used);
            color = MasterEventTheme.AccentText;
        }
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(color, text);
    }

    private static float PointsCountWidth(int used, int available)
    {
        var text = string.Format(Loc.Get("SheetV2.PointsFmt"), used, available);
        if (used > available) text += " · " + Loc.Get("SheetV2.PointsOver");
        else if (used < available) text += " · " + string.Format(Loc.Get("SheetV2.PointsLeftFmt"), available - used);
        return ImGui.CalcTextSize(text).X;
    }

    private static float StepperWidth =>
        Buttons.IconWidth(FontAwesomeIcon.Minus) + Buttons.IconWidth(FontAwesomeIcon.Plus) + 2f * ImGuiHelpers.GlobalScale;

    // Rend -1, +1 ou 0. Les points ne descendent jamais sous zéro.
    private static int DrawStepper(string id, string name, int points, bool canAdd)
    {
        var delta = 0;
        if (points <= 0) ImGui.BeginDisabled();
        if (QuietIconButton(FontAwesomeIcon.Minus, id + "_less", string.Format(Loc.Get("SheetV2.RemovePointFmt"), name))) delta = -1;
        if (points <= 0) ImGui.EndDisabled();
        ImGui.SameLine(0f, 2f * ImGuiHelpers.GlobalScale);
        if (!canAdd) ImGui.BeginDisabled();
        if (QuietIconButton(FontAwesomeIcon.Plus, id + "_more", string.Format(Loc.Get("SheetV2.AddPointFmt"), name))) delta = 1;
        if (!canAdd) ImGui.EndDisabled();
        return delta;
    }

    private static void Step(Dictionary<string, int> points, string id, int delta) =>
        points[id] = Math.Max(0, points.GetValueOrDefault(id) + delta);

    private void DrawProgressAttributesCard(PlayerSheet profile, Progression p)
    {
        var used = p.AttributePointsUsed;
        var available = p.AttributePointsAvailable;
        LayoutControls.BeginCard(Loc.Get("SheetV2.Attributes"), FontAwesomeIcon.Dumbbell, null,
            () => DrawPointsCount(used, available), PointsCountWidth(used, available));

        DrawProgressLegacy(profile, p);

        var attributes = p.Rules.Attributes;
        if (attributes.Count == 0)
        {
            ImGui.TextColored(MasterEventTheme.TextDim, Loc.Get("SheetV2.NoAttributes"));
            LayoutControls.EndCard();
            return;
        }

        var scale = ImGuiHelpers.GlobalScale;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var width = LayoutControls.CardContentWidth;
        var pad = 8f * scale;
        var line = ImGui.GetTextLineHeight();
        var valueHeight = line * AttributeValueScale;
        var height = pad * 2f + line * 2f + valueHeight + 4f * scale;
        // Colonnes équilibrées comme sur le portail : six attributs font une ligne de six ou deux de trois.
        var n = attributes.Count;
        var wide = n <= 6 ? n : (int)Math.Ceiling(n / Math.Ceiling(n / 6.0));
        var narrow = n <= 3 ? n : (int)Math.Ceiling(n / Math.Ceiling(n / 3.0));
        var minCell = pad * 2f + StepperWidth + ImGui.CalcTextSize("00").X * AttributeValueScale + spacing;
        var columns = (width - spacing * (wide - 1)) / wide >= minCell ? wide : narrow;
        var cellWidth = (width - spacing * (columns - 1)) / columns;
        var rows = (n + columns - 1) / columns;
        var origin = ImGui.GetCursorPos();
        var mainId = p.Class?.AttackAttributeId;
        var tile = new AttributeTile(cellWidth, height, pad, line, valueHeight, spacing);

        for (var i = 0; i < n; i++)
        {
            var a = attributes[i];
            var cell = origin + new Vector2(i % columns * (cellWidth + spacing), i / columns * (height + spacing));
            var delta = DrawAttributeTile(a, p, cell, tile, a.Id == mainId, used < available);
            if (delta == 0) continue;
            Step(p.Attributes, a.Id, delta);
            ProgressChanged(profile, p);
        }

        ImGui.SetCursorPos(origin + new Vector2(0f, rows * height + (rows - 1) * spacing));
        ImGui.Dummy(new Vector2(width, 0f));
        LayoutControls.EndCard();
    }

    private readonly record struct AttributeTile(float Width, float Height, float Pad, float Line, float ValueHeight, float Spacing);

    // Une case d'attribut : abréviation et nom, valeur en grand, pas à pas, détail de la base. Rend le pas demandé.
    private int DrawAttributeTile(ProgressionRules.Attribute a, Progression p, Vector2 cell, AttributeTile t, bool main, bool canAdd)
    {
        var (cellWidth, height, pad, line, valueHeight, spacing) = t;
        var scale = ImGuiHelpers.GlobalScale;
        var dl = ImGui.GetWindowDrawList();
        var name = RowName(a.Name, "SheetV2.UnnamedAttribute");
        var abbr = a.Abbr.Trim();
        var points = p.Attributes.GetValueOrDefault(a.Id);
        ImGui.SetCursorPos(cell);
        var min = ImGui.GetCursorScreenPos();
        var max = min + new Vector2(cellWidth, height);
        var rounding = 6f * scale;
        dl.AddRectFilled(min, max, ImGui.GetColorU32(MasterEventTheme.ThemeFrameBg), rounding);
        if (main) dl.AddRect(min, max, ImGui.GetColorU32(MasterEventTheme.AccentColor with { W = 0.7f }), rounding, ImDrawFlags.None, 1.5f * scale);

        // Abréviation puis nom complet, l'infobulle rend ce que la case coupe.
        var room = cellWidth - pad * 2f;
        var head = abbr.Length > 0 ? abbr : name;
        var headColor = main ? MasterEventTheme.AccentText : MasterEventTheme.TextStrong;
        dl.AddText(min + new Vector2(pad, pad), ImGui.GetColorU32(headColor), TextFit.Fit(head, room));
        var headWidth = ImGui.CalcTextSize(head).X;
        if (abbr.Length > 0 && headWidth + spacing < room)
            dl.AddText(min + new Vector2(pad + headWidth + spacing, pad), ImGui.GetColorU32(MasterEventTheme.TextDim),
                TextFit.Fit(name, room - headWidth - spacing));
        if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(min, min + new Vector2(cellWidth, pad + line)))
            ImGui.SetTooltip(main ? $"{name}\n{Loc.Get("SheetV2.MainAttribute")}" : name);

        var valueY = cell.Y + pad + line + 2f * scale;
        ImGui.SetCursorPos(new Vector2(cell.X + pad, valueY));
        ImGui.SetWindowFontScale(AttributeValueScale);
        ImGui.TextColored(MasterEventTheme.TextStrong, p.Attribute(a.Id).ToString());
        ImGui.SetWindowFontScale(1f);

        ImGui.SetCursorPos(new Vector2(cell.X + cellWidth - pad - StepperWidth, valueY + (valueHeight - ImGui.GetFrameHeight()) / 2f));
        var delta = DrawStepper("attr_" + a.Id, name, points, canAdd);

        var detail = points > 0
            ? string.Format(Loc.Get("SheetV2.AttributeDetailFmt"), a.Default, points)
            : string.Format(Loc.Get("SheetV2.CombatBaseFmt"), a.Default);
        dl.AddText(min + new Vector2(pad, height - pad - line), ImGui.GetColorU32(points > 0 ? MasterEventTheme.AccentText : MasterEventTheme.TextDim),
            TextFit.Fit(detail, room));
        return delta;
    }

    private const float AttributeValueScale = 1.5f;

    // Fiche remplie avant les règles : ses anciennes stats proposent une répartition, à vérifier.
    private void DrawProgressLegacy(PlayerSheet profile, Progression p)
    {
        if (progressLegacyDone)
        {
            ImGui.TextColored(MasterEventTheme.SuccessColor, Loc.Get("SheetV2.LegacyDone"));
            return;
        }
        if (progressLegacyStale)
        {
            var generated = p.Rules.GeneratedIds();
            progressLegacy = p.LegacyValues(profile.Stats?.Where(s => !generated.Contains(s.Id)) ?? []);
            progressLegacyStale = false;
        }
        if (progressLegacy is not { } legacy) return;

        ImGui.PushStyleColor(ImGuiCol.Text, MasterEventTheme.MutedTextColor);
        ImGui.TextUnformatted(string.Format(Loc.Get("SheetV2.LegacyFmt"), legacy.Attributes.Count, legacy.Skills.Count));
        ImGui.PopStyleColor();
        if (TintedButton(Loc.Get("SheetV2.LegacyImport") + "##ash_legacy"))
        {
            foreach (var (id, v) in legacy.Attributes) p.Attributes[id] = v;
            foreach (var (id, v) in legacy.Skills) p.Skills[id] = v;
            ProgressChanged(profile, p);
            progressLegacyDone = true;
        }
        ImGuiHelpers.ScaledDummy(2f);
    }

    private void DrawProgressSkillsCard(PlayerSheet profile, Progression p)
    {
        var used = p.SkillPointsUsed;
        var available = p.SkillPointsAvailable;
        LayoutControls.BeginCard(Loc.Get("SheetV2.Skills"), FontAwesomeIcon.ListOl, null,
            () => DrawPointsCount(used, available), PointsCountWidth(used, available));

        var scale = ImGuiHelpers.GlobalScale;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var width = LayoutControls.CardContentWidth;
        var skills = p.Rules.Skills;
        // Deux colonnes dès que la place le permet : la liste se lit d'un coup d'œil, sans grand vide au milieu.
        var columns = width >= 620f * scale && skills.Count > 4 ? 2 : 1;
        var gutter = 18f * scale;
        var columnWidth = (width - gutter * (columns - 1)) / columns;
        var perColumn = (skills.Count + columns - 1) / columns;
        var rowHeight = ImGui.GetFrameHeight() + 4f * scale;
        var headerHeight = ImGui.GetTextLineHeight() + 4f * scale;
        var origin = ImGui.GetCursorPos();
        var canAdd = used < available;

        for (var c = 0; c < columns; c++)
        {
            var x = origin.X + c * (columnWidth + gutter);
            var layout = SkillColumns(x, columnWidth);
            DrawSkillHeader(layout, origin.Y);
            for (var r = 0; r < perColumn; r++)
            {
                var index = c * perColumn + r;
                if (index >= skills.Count) break;
                var delta = DrawSkillRow(p, skills[index], layout, origin.Y + headerHeight + r * rowHeight, rowHeight, r % 2 == 1, canAdd);
                if (delta == 0) continue;
                Step(p.Skills, skills[index].Id, delta);
                ProgressChanged(profile, p);
            }
        }

        ImGui.SetCursorPos(origin + new Vector2(0f, headerHeight + perColumn * rowHeight));
        ImGui.Dummy(new Vector2(width, 0f));
        LayoutControls.EndCard();
    }

    private readonly record struct SkillLayout(float X, float Width, float NameRoom, float AttrX, bool ShowAttr,
        float PointsX, float PointsWidth, float StepperX, float TotalX, float TotalWidth);

    private static SkillLayout SkillColumns(float x, float width)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var pad = 6f * scale;
        var totalWidth = Math.Max(ImGui.CalcTextSize("+00").X, ImGui.CalcTextSize(Loc.Get("SheetV2.ColTotal")).X);
        var pointsWidth = ImGui.CalcTextSize("00").X;
        var attrWidth = Math.Max(ImGui.CalcTextSize("WWW 00").X, ImGui.CalcTextSize(Loc.Get("SheetV2.ColAttribute")).X);
        var totalX = x + width - pad - totalWidth;
        var stepperX = totalX - spacing * 2f - StepperWidth;
        var pointsX = stepperX - spacing - pointsWidth;
        var attrX = pointsX - spacing * 3f - attrWidth;
        var showAttr = attrX - x > 110f * scale;
        var nameRoom = (showAttr ? attrX : pointsX) - x - pad - spacing;
        return new SkillLayout(x, width, nameRoom, attrX, showAttr, pointsX, pointsWidth, stepperX, totalX, totalWidth);
    }

    private static void DrawSkillHeader(SkillLayout l, float y)
    {
        var pad = 6f * ImGuiHelpers.GlobalScale;
        void At(float x, string text)
        {
            ImGui.SetCursorPos(new Vector2(x, y));
            ImGui.TextColored(MasterEventTheme.TextDim, text);
        }
        At(l.X + pad, Loc.Get("SheetV2.ColSkill"));
        if (l.ShowAttr) At(l.AttrX, Loc.Get("SheetV2.ColAttribute"));
        var points = Loc.Get("SheetV2.ColPoints");
        At(l.PointsX + (l.StepperX + StepperWidth - l.PointsX - ImGui.CalcTextSize(points).X) / 2f, points);
        var total = Loc.Get("SheetV2.ColTotal");
        At(l.TotalX + l.TotalWidth - ImGui.CalcTextSize(total).X, total);
    }

    // Une ligne sur deux teintée. Rend -1, +1 ou 0 selon le bouton pressé.
    private static int DrawSkillRow(Progression p, ProgressionRules.Skill s, SkillLayout l, float y, float rowHeight, bool shaded, bool canAdd)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var pad = 6f * scale;
        var name = RowName(s.Name, "SheetV2.UnnamedSkill");
        var linked = p.Rules.FindAttribute(s.AttributeId);
        var attr = linked == null ? "-" : $"{linked.Abbr.Trim()} {p.Attribute(linked.Id)}";
        var points = p.Skills.GetValueOrDefault(s.Id);
        var total = p.Skill(s);
        var textY = y + (rowHeight - ImGui.GetTextLineHeight()) / 2f;

        ImGui.SetCursorPos(new Vector2(l.X, y));
        var min = ImGui.GetCursorScreenPos();
        if (shaded)
            ImGui.GetWindowDrawList().AddRectFilled(min, min + new Vector2(l.Width, rowHeight),
                ImGui.GetColorU32(MasterEventTheme.ThemeFrameBg with { W = MasterEventTheme.ThemeFrameBg.W * 0.6f }), 4f * scale);

        ImGui.SetCursorPos(new Vector2(l.X + pad, textY));
        var shown = TextFit.Fit(name, l.NameRoom);
        ImGui.TextColored(points > 0 ? MasterEventTheme.TextStrong : MasterEventTheme.TextSecondary, shown);
        if (ImGui.IsItemHovered() && (shown != name || !l.ShowAttr)) ImGui.SetTooltip(l.ShowAttr ? name : $"{name} ({attr})");

        if (l.ShowAttr)
        {
            ImGui.SetCursorPos(new Vector2(l.AttrX, textY));
            ImGui.TextColored(MasterEventTheme.TextDim, attr);
        }

        var pointsText = points == 0 ? "-" : points.ToString();
        ImGui.SetCursorPos(new Vector2(l.PointsX + l.PointsWidth - ImGui.CalcTextSize(pointsText).X, textY));
        ImGui.TextColored(points > 0 ? MasterEventTheme.AccentText : MasterEventTheme.TextDim, pointsText);

        ImGui.SetCursorPos(new Vector2(l.StepperX, y + (rowHeight - ImGui.GetFrameHeight()) / 2f));
        var delta = DrawStepper("skill_" + s.Id, name, points, canAdd);

        var totalText = StatDisplay.Signed(total);
        ImGui.SetCursorPos(new Vector2(l.TotalX + l.TotalWidth - ImGui.CalcTextSize(totalText).X, textY));
        ImGui.TextColored(SignedColor(total), totalText);
        return delta;
    }

    private static Vector4 SignedColor(int value)
    {
        if (value > 0) return MasterEventTheme.TextStrong;
        return value < 0 ? MasterEventTheme.DangerColor : MasterEventTheme.TextDim;
    }

    // ─── Capacités personnelles ──────────────────────────────────────────────────────────

    private void DrawProgressAbilitiesCard(Progression p)
    {
        var count = p.Abilities.Count;
        var allowed = p.AllowedAbilities;
        var countText = string.Format(Loc.Get("SheetV2.AbilitiesCountFmt"), count, allowed);
        LayoutControls.BeginCard(Loc.Get("SheetV2.Abilities"), FontAwesomeIcon.Star, null, () =>
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(count > allowed ? MasterEventTheme.DangerColor : MasterEventTheme.TextSecondary, countText);
        }, ImGui.CalcTextSize(countText).X);

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var width = LayoutControls.CardContentWidth;
        var removeWidth = Buttons.IconWidth(FontAwesomeIcon.Times);
        var usesWidth = Math.Min(160f * ImGuiHelpers.GlobalScale, width * 0.35f);
        var nameWidth = width - usesWidth - removeWidth - spacing * 2f;
        var remove = -1;

        // Nom, utilisation et retrait sur une ligne, l'effet en pleine largeur dessous : il fait souvent une phrase.
        for (var i = 0; i < p.Abilities.Count; i++)
        {
            var a = p.Abilities[i];
            ImGui.PushID("ability_" + i);
            if (i > 0) ImGuiHelpers.ScaledDummy(4f);
            ImGui.SetNextItemWidth(nameWidth);
            if (ImGui.InputTextWithHint("##name", Loc.Get("SheetV2.AbilityName"), ref a.Name, Progression.NameMax)) editingDirty = true;
            ImGui.SameLine();
            ImGui.SetNextItemWidth(usesWidth);
            if (ImGui.InputTextWithHint("##uses", Loc.Get("SheetV2.AbilityUses"), ref a.Uses, Progression.UsesMax)) editingDirty = true;
            ImGui.SameLine();
            if (QuietIconButton(FontAwesomeIcon.Times, "remove", Loc.Get("SheetV2.RemoveAbility"))) remove = i;
            ImGui.SetNextItemWidth(width);
            if (ImGui.InputTextWithHint("##effect", Loc.Get("SheetV2.AbilityEffect"), ref a.Effect, Progression.EffectMax)) editingDirty = true;
            if (a.Effect.Length > 0 && ImGui.IsItemHovered() && !ImGui.IsItemActive() && ImGui.CalcTextSize(a.Effect).X > width)
                ImGui.SetTooltip(a.Effect);
            ImGui.PopID();
        }
        if (remove >= 0)
        {
            p.Abilities.RemoveAt(remove);
            editingDirty = true;
        }

        var full = p.Abilities.Count >= Progression.MaxAbilities;
        if (full) ImGui.BeginDisabled();
        if (QuietButton(Loc.Get("SheetV2.AddAbility") + "##ash_add_ability"))
        {
            p.Abilities.Add(new ProgressionAbility());
            editingDirty = true;
        }
        if (full) ImGui.EndDisabled();

        ImGui.PushStyleColor(ImGuiCol.Text, MasterEventTheme.MutedTextColor);
        ImGui.TextUnformatted(Loc.Get("SheetV2.AbilitiesHint"));
        ImGui.PopStyleColor();

        LayoutControls.EndCard();
    }

    // Repliées par défaut : elles ne servent plus qu'à la reprise, le modèle doit les retirer.
    private void DrawProgressLegacyStatsCard(List<StatValue> legacy)
    {
        var toggle = Loc.Get(progressLegacyOpen ? "SheetV2.Hide" : "SheetV2.Show");
        LayoutControls.BeginCard($"{Loc.Get("SheetV2.LegacyStats")} ({legacy.Count})", FontAwesomeIcon.History, null, () =>
        {
            if (QuietButton(toggle + "##ash_legacy_toggle")) progressLegacyOpen = !progressLegacyOpen;
        }, Buttons.TextWidth(toggle));

        ImGui.PushStyleColor(ImGuiCol.Text, MasterEventTheme.MutedTextColor);
        ImGui.TextUnformatted(Loc.Get("SheetV2.LegacyStatsHint"));
        ImGui.PopStyleColor();
        if (progressLegacyOpen)
        {
            ImGuiHelpers.ScaledDummy(4f);
            DrawSheetStatGrid(legacy);
        }

        LayoutControls.EndCard();
    }
}
