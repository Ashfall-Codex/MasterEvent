using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace MasterEvent.UI.Components;

// Texte de plusieurs paragraphes : l'ImGui de Dalamud ne replie pas un champ de saisie, alors le texte
// se lit replié à la largeur et ne passe en saisie multiligne qu'au clic.
public static class LongTextField
{
    private const int MinEditLines = 3, MaxEditLines = 12;

    private static uint editing;
    private static bool focusPending;

    public static bool Draw(string id, ref string text, int maxLength, float width, string hint)
    {
        var key = ImGui.GetID(id);
        return editing == key ? DrawEditor(id, ref text, maxLength, width) : DrawReader(id, key, text, width, hint);
    }

    private static bool DrawEditor(string id, ref string text, int maxLength, float width)
    {
        var lines = text.Count(c => c == '\n') + 2;
        var height = Math.Clamp(lines, MinEditLines, MaxEditLines) * ImGui.GetTextLineHeight()
                     + ImGui.GetStyle().FramePadding.Y * 2f;
        if (focusPending)
        {
            ImGui.SetKeyboardFocusHere();
            focusPending = false;
        }
        var changed = ImGui.InputTextMultiline(id, ref text, maxLength, new Vector2(width, height));
        if (ImGui.IsItemDeactivated()) editing = 0;
        return changed;
    }

    private static bool DrawReader(string id, uint key, string text, float width, string hint)
    {
        var style = ImGui.GetStyle();
        var inner = width - style.FramePadding.X * 2f;
        var empty = text.Length == 0;
        var shown = empty ? hint : text;
        var textHeight = Math.Max(ImGui.CalcTextSize(shown, false, inner).Y, ImGui.GetTextLineHeight());
        var size = new Vector2(width, textHeight + style.FramePadding.Y * 2f);

        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id + "_read", size);
        var hovered = ImGui.IsItemHovered();
        var after = ImGui.GetCursorPos();

        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos, pos + size, ImGui.GetColorU32(hovered ? ImGuiCol.FrameBgHovered : ImGuiCol.FrameBg), style.FrameRounding);
        if (style.FrameBorderSize > 0f)
            dl.AddRect(pos, pos + size, ImGui.GetColorU32(ImGuiCol.Border), style.FrameRounding, ImDrawFlags.None, style.FrameBorderSize);

        ImGui.SetCursorScreenPos(pos + style.FramePadding);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + inner);
        if (empty) ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        ImGui.TextUnformatted(shown);
        if (empty) ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        ImGui.SetCursorPos(after);

        if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.TextInput);
        if (!clicked) return false;
        editing = key;
        focusPending = true;
        return false;
    }
}
