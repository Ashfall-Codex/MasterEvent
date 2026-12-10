using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace MasterEvent.UI.Components;

// Case à cocher cerclée : vide elle garde un contour, cochée elle se remplit de l'accent.
// Sans contour, la case se fondait dans le fond de la fenêtre et son état se lisait mal.
public static class ThemedCheckbox
{
    public static bool Draw(string label, ref bool value)
    {
        var accent = MasterEventTheme.AccentColor;
        var accentLit = Vector4.Lerp(accent, MasterEventTheme.TextStrong, 0.15f);

        using var borderSize = ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, MathF.Max(1f, 1.5f * ImGuiHelpers.GlobalScale));
        using var colors = ImRaii.PushColor(ImGuiCol.Border, value ? accent : MasterEventTheme.AccentText)
            .Push(ImGuiCol.FrameBg, value ? accent : MasterEventTheme.ThemeWindowBg)
            .Push(ImGuiCol.FrameBgHovered, value ? accentLit : MasterEventTheme.ThemeFrameBgHovered)
            .Push(ImGuiCol.FrameBgActive, value ? accentLit : MasterEventTheme.ThemeFrameBgActive)
            .Push(ImGuiCol.CheckMark, MasterEventTheme.TextStrong);

        return ImGui.Checkbox(label, ref value);
    }
}
