using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BartenderSim;

public sealed class ResultPanel
{
    private const int MaximumCustomNameLength = 64;
    private const string CustomDrinkPopup = "Name your drink###BartenderSimCustomDrink";

    private readonly BarSession session;
    private bool openCustomDrink;
    private string customDrinkName = string.Empty;

    public ResultPanel(BarSession session)
    {
        this.session = session;
    }

    public void Draw(float scale)
    {
        var match = session.Match;
        var verdict = session.Verdict;
        if (match != null)
        {
            ImGui.TextColored(NeonTheme.Cyan, match.Name);
            ImGui.TextColored(NeonTheme.Muted, $"{match.Price} gil");
        }
        else if (verdict != null)
        {
            ImGui.TextColored(NeonTheme.Fail, verdict.Recipe?.Name ?? "House mistake");
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(NeonTheme.Muted, DrinkJudge.PanelNote(verdict));
            ImGui.PopTextWrapPos();
        }

        ImGui.Spacing();
        if (ImGui.Button(match != null ? "Serve" : "Serve anyway", new Vector2(-1, 0)) && verdict != null)
        {
            session.Serve(verdict);
        }

        if (match == null && ImGui.Button("Serve as custom drink", new Vector2(-1, 0)))
        {
            customDrinkName = string.Empty;
            openCustomDrink = true;
        }

        if (ImGui.Button("Pour it out", new Vector2(-1, 0)))
        {
            session.PourOut();
        }

        DrawCustomDrinkPrompt(scale);
    }

    private void DrawCustomDrinkPrompt(float scale)
    {
        if (openCustomDrink)
        {
            openCustomDrink = false;
            ImGui.OpenPopup(CustomDrinkPopup);
        }

        if (!ImGui.BeginPopupModal(CustomDrinkPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            return;
        }

        ImGui.TextUnformatted("What do you call this drink?");
        if (ImGui.IsWindowAppearing())
        {
            ImGui.SetKeyboardFocusHere();
        }

        ImGui.SetNextItemWidth(260f * scale);
        var submitted = ImGui.InputTextWithHint("##customName", "Drink name", ref customDrinkName, MaximumCustomNameLength, ImGuiInputTextFlags.EnterReturnsTrue);
        var name = customDrinkName.Trim();
        using (NeonTheme.DisabledWhen(name.Length == 0))
        {
            submitted |= ImGui.Button("Serve");
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            ImGui.CloseCurrentPopup();
        }

        if (submitted && name.Length > 0)
        {
            session.Serve(DrinkJudge.Custom(name));
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }
}
