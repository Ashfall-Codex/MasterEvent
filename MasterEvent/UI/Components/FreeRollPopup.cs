using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using MasterEvent.Localization;
using MasterEvent.Services;

namespace MasterEvent.UI.Components;

// Le réglage vit dans la configuration et n'est enregistré qu'au lancer : relancer son 2d6 se fait en deux clics.
public static class FreeRollPopup
{
    private static readonly int[] PresetFaces = [4, 6, 8, 10, 12, 20, 100];
    private static readonly string[] PresetLabels = PresetFaces.Select(faces => "d" + faces).ToArray();
    private static readonly string[] KeepModes = [DiceKeep.Sum, DiceKeep.Highest, DiceKeep.Lowest];
    private static readonly string[] RowLabels = ["Dice.Faces", "Dice.Count", "Dice.FreeKeep", "Dice.FreeBonus"];

    private const float MinWidth = 280f;
    private const float MaxWidth = 340f;
    private const float StepperWidth = 118f;
    private const float EstimatedHeight = 240f;

    private static Vector2 anchorMin;
    private static Vector2 anchorMax;
    private static float lastHeight;

    // À appeler depuis le clic de la tuile : la fenêtre se pose sous elle plutôt que sous la souris.
    public static void Open(string id)
    {
        anchorMin = ImGui.GetItemRectMin();
        anchorMax = ImGui.GetItemRectMax();
        lastHeight = 0f;
        ImGui.OpenPopup(id);
    }

    public static void Draw(string id, Configuration config, Action<FreeRoll> onRoll)
    {
        if (!ImGui.IsPopupOpen(id)) return;

        var scale = ImGuiHelpers.GlobalScale;
        Place(scale);
        if (!ImGui.BeginPopup(id)) return;

        var content = ImGui.GetContentRegionAvail().X;
        var labelWidth = RowLabels.Max(key => ImGui.CalcTextSize(Loc.Get(key)).X) + 14f * scale;
        var stepperWidth = StepperWidth * scale;

        ImGui.TextColored(MasterEventTheme.AccentText, Loc.Get("Dice.FreeTitle"));
        ImGuiHelpers.ScaledDummy(2f);

        var preset = Array.IndexOf(PresetFaces, config.FreeRollFaces);
        var picked = SegmentedControl.Draw("free_preset", PresetLabels, preset, content);
        if (picked >= 0 && picked != preset) config.FreeRollFaces = PresetFaces[picked];
        ImGuiHelpers.ScaledDummy(2f);

        var faces = config.FreeRollFaces;
        Label("Dice.Faces", stepperWidth);
        if (Stepper("free_faces", ref faces, FreeRoll.MinFaces, FreeRoll.MaxFaces, stepperWidth))
            config.FreeRollFaces = faces;

        var count = config.FreeRollCount;
        Label("Dice.Count", stepperWidth);
        if (Stepper("free_count", ref count, 1, FreeRoll.MaxCount, stepperWidth))
            config.FreeRollCount = count;

        // Toujours là, grisé pour un seul dé : la fenêtre ne change pas de hauteur sous la souris.
        var keepWidth = content - labelWidth;
        Label("Dice.FreeKeep", keepWidth);
        using (ImRaii.Disabled(config.FreeRollCount < 2))
        {
            var labels = new[] { Loc.Get("Dice.FreeKeepSum"), Loc.Get("Dice.FreeKeepHighest"), Loc.Get("Dice.FreeKeepLowest") };
            var selected = Math.Max(0, Array.IndexOf(KeepModes, DiceKeep.Normalize(config.FreeRollKeep)));
            config.FreeRollKeep = KeepModes[SegmentedControl.Draw("free_keep", labels, selected, keepWidth)];
        }

        var bonus = config.FreeRollBonus;
        Label("Dice.FreeBonus", stepperWidth);
        if (Stepper("free_bonus", ref bonus, -FreeRoll.MaxBonus, FreeRoll.MaxBonus, stepperWidth))
            config.FreeRollBonus = bonus;

        ImGuiHelpers.ScaledDummy(4f);
        var roll = new FreeRoll(config.FreeRollCount, config.FreeRollFaces, config.FreeRollKeep, config.FreeRollBonus).Clamped();
        var action = string.Format(Loc.Get("Dice.FreeRollFmt"), FreeDice.Label(roll.Formula, roll.Keep, roll.Bonus));
        if (Buttons.Primary(action + "##free_roll", content, ImGui.GetFrameHeight() * 1.15f))
        {
            config.Save();
            onRoll(roll);
            ImGui.CloseCurrentPopup();
        }

        lastHeight = ImGui.GetWindowSize().Y;
        ImGui.EndPopup();
    }

    // Sous la tuile, dans la largeur de la fenêtre qui l'ouvre ; au-dessus si le bas de l'écran manque.
    private static void Place(float scale)
    {
        var hostPos = ImGui.GetWindowPos();
        var hostWidth = ImGui.GetWindowSize().X;
        var width = Math.Clamp(hostWidth, MinWidth * scale, MaxWidth * scale);
        var gap = 4f * scale;

        var x = hostWidth > width ? Math.Clamp(anchorMin.X, hostPos.X, hostPos.X + hostWidth - width) : hostPos.X;
        var y = anchorMax.Y + gap;

        // Une fenêtre sortie du jeu a son propre viewport : ses bornes ne sont pas celles de l'écran.
        var screen = ImGui.GetMainViewport();
        if (ImGui.GetWindowViewport().ID == screen.ID)
        {
            var height = lastHeight > 0f ? lastHeight : EstimatedHeight * scale;
            if (y + height > screen.WorkPos.Y + screen.WorkSize.Y)
                y = Math.Max(screen.WorkPos.Y, anchorMin.Y - gap - height);
            x = Math.Clamp(x, screen.WorkPos.X, Math.Max(screen.WorkPos.X, screen.WorkPos.X + screen.WorkSize.X - width));
        }

        ImGui.SetNextWindowPos(new Vector2(x, y));
        ImGui.SetNextWindowSize(new Vector2(width, 0f));
    }

    private static void Label(string key, float controlWidth)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(MasterEventTheme.TextSecondary, Loc.Get(key));
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0f, ImGui.GetContentRegionAvail().X - controlWidth));
    }

    private static bool Stepper(string id, ref int value, int min, int max, float width)
    {
        var before = value;
        var side = ImGui.GetFrameHeight();
        var gap = 2f * ImGuiHelpers.GlobalScale;
        var fieldWidth = width - (side + gap) * 2f;

        ImGui.PushID(id);
        if (StepButton("-", side, value <= min)) value--;

        // InputInt n'a pas d'alignement : la marge intérieure centre la valeur entre les deux boutons.
        var padding = ImGui.GetStyle().FramePadding;
        var centered = Math.Max(padding.X, (fieldWidth - ImGui.CalcTextSize(value.ToString()).X) * 0.5f);
        ImGui.SameLine(0f, gap);
        ImGui.SetNextItemWidth(fieldWidth);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, padding with { X = centered });
        ImGui.InputInt("##value", ref value, 0, 0);
        ImGui.PopStyleVar();

        ImGui.SameLine(0f, gap);
        if (StepButton("+", side, value >= max)) value++;
        ImGui.PopID();

        value = Math.Clamp(value, min, max);
        return value != before;
    }

    private static bool StepButton(string label, float side, bool atLimit)
    {
        using var disabled = ImRaii.Disabled(atLimit);
        ImGui.PushStyleColor(ImGuiCol.Button, MasterEventTheme.TextStrong with { W = 0.07f });
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, MasterEventTheme.AccentColor with { W = 0.25f });
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, MasterEventTheme.AccentColor with { W = 0.4f });
        ImGui.PushButtonRepeat(true);
        var clicked = ImGui.Button(label, new Vector2(side, side));
        ImGui.PopButtonRepeat();
        ImGui.PopStyleColor(3);
        return clicked;
    }
}
