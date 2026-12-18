using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BartenderSim;

public sealed class PreparationPanel
{
    private const float GlassChoiceSize = 56f;
    private const float GarnishSlotSize = 40f;

    private readonly IngredientBook book;
    private readonly GlassArt glassArt;
    private readonly BarSession session;

    public PreparationPanel(IngredientBook book, GlassArt glassArt, BarSession session)
    {
        this.book = book;
        this.glassArt = glassArt;
        this.session = session;
    }

    public static float Height(float scale)
    {
        var style = ImGui.GetStyle();
        return (GlassChoiceSize * scale)
            + (ImGui.GetFrameHeightWithSpacing() * 3f)
            + (GarnishSlotSize * scale) + style.ItemSpacing.Y
            + (ImGui.GetTextLineHeightWithSpacing() * 2f)
            + (style.ItemSpacing.Y * 4f)
            + (style.WindowPadding.Y * 2f);
    }

    public void Draw(float scale)
    {
        ImGui.TextColored(NeonTheme.Neon, "PREPARATION");
        for (var value = MixMethod.Build; value <= MixMethod.Shake; value++)
        {
            if (value != MixMethod.Build)
            {
                ImGui.SameLine();
            }

            if (ImGui.RadioButton(BarMenu.Label(value), session.Method == value))
            {
                session.SetMethod(value);
            }
        }

        var onIce = session.OnIce;
        if (ImGui.Checkbox("On ice", ref onIce))
        {
            session.SetOnIce(onIce);
        }

        ImGui.SameLine();
        var rim = session.Rim;
        if (ImGui.Checkbox("Rim", ref rim))
        {
            session.SetRim(rim);
        }

        ImGui.SameLine();
        var strain = session.Strain;
        if (ImGui.Checkbox("Strain", ref strain))
        {
            session.SetStrain(strain);
        }

        DrawGarnishRow(ImGui.GetCursorPosY(), scale);

        ImGui.TextColored(NeonTheme.Neon, "GLASS");
        DrawGlassChoices(scale);
    }

    private void DrawGarnishRow(float rowStart, float scale)
    {
        var size = new Vector2(GarnishSlotSize * scale);
        ImGui.SetCursorPosY(rowStart + ((size.Y - ImGui.GetTextLineHeight()) * 0.5f));
        ImGui.TextUnformatted("Garnish:");
        session.HoveredGarnishSlot = BarSession.NoGarnishSlot;
        for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart);
            ImGui.PushID(slot);
            DrawGarnishSlot(slot, size, scale);
            ImGui.PopID();
        }
    }

    private void DrawGarnishSlot(int slot, Vector2 size, float scale)
    {
        var topLeft = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##garnishSlot", size);
        var hovered = ImGui.IsItemHovered();
        var hoveringGarnish = session.IsDragging && ImGui.IsMouseHoveringRect(topLeft, topLeft + size, false);
        if (hoveringGarnish)
        {
            session.HoveredGarnishSlot = slot;
        }

        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, hoveringGarnish ? 0.14f : 0.05f)), 6f * scale);
        var garnish = session.GarnishAt(slot);
        if (garnish != null)
        {
            var inset = new Vector2(PantryPanel.IconInset * scale);
            drawList.AddImage(book.Texture(garnish).GetWrapOrEmpty().Handle, topLeft + inset, topLeft + size - inset);
        }

        var frame = hoveringGarnish ? NeonTheme.Cyan : NeonTheme.NeonDim;
        drawList.AddRect(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(frame), 6f * scale, ImDrawFlags.None, 1.5f * scale);

        if (!hovered || session.IsDragging)
        {
            return;
        }

        if (garnish == null)
        {
            ImGui.SetTooltip("Drag an ingredient here to garnish the drink.");
            return;
        }

        ImGui.SetTooltip($"{garnish.Entry.Name}\nRight-click to take it off.");
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            session.RemoveGarnish(slot);
        }
    }

    private void DrawGlassChoices(float scale)
    {
        const int GlassCount = (int)GlassKind.CoffeeCup + 1;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var fitting = (ImGui.GetContentRegionAvail().X - (spacing * (GlassCount - 1))) / GlassCount;
        var size = new Vector2(MathF.Min(GlassChoiceSize * scale, fitting));
        for (var value = GlassKind.Tumbler; value <= GlassKind.CoffeeCup; value++)
        {
            if (value != GlassKind.Tumbler)
            {
                ImGui.SameLine();
            }

            ImGui.PushID((int)value);
            var topLeft = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton("##glass", size))
            {
                session.SetGlass(value);
            }

            var hovered = ImGui.IsItemHovered();
            var drawList = ImGui.GetWindowDrawList();
            var frame = session.Glass == value ? NeonTheme.Cyan : hovered ? NeonTheme.Neon : NeonTheme.NeonDim;
            drawList.AddRect(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(frame), 4f * scale, ImDrawFlags.None, 1.5f * scale);
            drawList.AddImage(glassArt.Glass(value).GetWrapOrEmpty().Handle, topLeft, topLeft + size);
            if (hovered)
            {
                ImGui.SetTooltip(BarMenu.Label(value));
            }

            ImGui.PopID();
        }
    }
}
