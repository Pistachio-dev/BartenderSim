using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BartenderSim;

public static class NeonTheme
{
    public static readonly Vector4 Night = new(0.06f, 0.05f, 0.1f, 0.97f);
    public static readonly Vector4 Panel = new(0.1f, 0.08f, 0.16f, 1f);
    public static readonly Vector4 Neon = new(1f, 0.3f, 0.65f, 1f);
    public static readonly Vector4 NeonDim = new(0.55f, 0.15f, 0.38f, 1f);
    public static readonly Vector4 Cyan = new(0.35f, 0.95f, 1f, 1f);
    public static readonly Vector4 Muted = new(0.62f, 0.58f, 0.72f, 1f);
    public static readonly Vector4 Fail = new(1f, 0.55f, 0.4f, 1f);

    private const int StyleColorCount = 12;
    private const int StyleVarCount = 2;

    public static void Push()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Night);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Panel);
        ImGui.PushStyleColor(ImGuiCol.TitleBg, Night);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, NeonDim);
        ImGui.PushStyleColor(ImGuiCol.Border, NeonDim);
        ImGui.PushStyleColor(ImGuiCol.Button, NeonDim);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Neon);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Cyan);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Night);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Cyan);
        ImGui.PushStyleColor(ImGuiCol.Header, NeonDim);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Neon);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 6f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 4f);
    }

    public static void Pop()
    {
        ImGui.PopStyleVar(StyleVarCount);
        ImGui.PopStyleColor(StyleColorCount);
    }

    public static DisabledScope DisabledWhen(bool disabled)
    {
        return new DisabledScope(disabled);
    }

    public readonly ref struct DisabledScope
    {
        public DisabledScope(bool disabled)
        {
            ImGui.BeginDisabled(disabled);
        }

        public void Dispose()
        {
            ImGui.EndDisabled();
        }
    }
}
