using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class IconPickerPanel
{
    private const float HeaderIconSize = 32f;
    private const float CategoryListWidth = 230f;

    private readonly ITextureProvider textureProvider;
    private readonly string clickHint;
    private readonly float gridIconSize;
    private readonly Action<uint> pick;
    private int selectedIndex = -1;

    public IconPickerPanel(ITextureProvider textureProvider, string clickHint, float gridIconSize, Action<uint> pick)
    {
        this.textureProvider = textureProvider;
        this.clickHint = clickHint;
        this.gridIconSize = gridIconSize;
        this.pick = pick;
    }

    public void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;

        if (ImGui.BeginChild("##categories", new Vector2(CategoryListWidth * scale, 0), true))
        {
            DrawCategoryList(scale);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##icons", Vector2.Zero, true))
        {
            DrawSelectedCategory(scale);
        }

        ImGui.EndChild();
    }

    private void DrawCategoryList(float scale)
    {
        var iconSize = new Vector2(HeaderIconSize * scale);
        var textOffset = (iconSize.Y - ImGui.GetTextLineHeight()) * 0.5f;
        for (var index = 0; index < IconCategory.All.Length; index++)
        {
            var category = IconCategory.All[index];
            var rowStart = ImGui.GetCursorPos();
            if (ImGui.Selectable(category.SelectableId, index == selectedIndex, ImGuiSelectableFlags.None, new Vector2(0, iconSize.Y)))
            {
                selectedIndex = index;
            }

            ImGui.SetCursorPos(rowStart);
            var texture = textureProvider.GetFromGameIcon(new GameIconLookup(category.HeaderIconId)).GetWrapOrEmpty();
            ImGui.Image(texture.Handle, iconSize);
            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart.Y + textOffset);
            ImGui.TextUnformatted(category.Label);
        }
    }

    private void DrawSelectedCategory(float scale)
    {
        if (selectedIndex < 0)
        {
            ImGui.TextWrapped("Pick a category on the left to see its icons.");
            return;
        }

        var category = IconCategory.All[selectedIndex];
        category.EnsureIcons(textureProvider, selectedIndex);

        ImGui.TextUnformatted(category.Label);
        ImGui.TextDisabled(category.Summary);
        ImGui.Separator();

        var iconIds = category.IconIds!;
        if (iconIds.Length == 0)
        {
            return;
        }

        var iconSize = new Vector2(gridIconSize * scale);
        var spacing = ImGui.GetStyle().ItemSpacing;
        var columns = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + spacing.X) / (iconSize.X + spacing.X)));
        var rows = (iconIds.Length + columns - 1) / columns;

        var clipper = ImGui.ImGuiListClipper();
        clipper.Begin(rows, iconSize.Y + spacing.Y);
        while (clipper.Step())
        {
            for (var row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
            {
                DrawRow(iconIds, row, columns, iconSize);
            }
        }

        clipper.End();
        clipper.Destroy();
    }

    private void DrawRow(uint[] iconIds, int row, int columns, Vector2 iconSize)
    {
        var firstIndex = row * columns;
        var lastIndex = Math.Min(firstIndex + columns, iconIds.Length);
        for (var index = firstIndex; index < lastIndex; index++)
        {
            if (index > firstIndex)
            {
                ImGui.SameLine();
            }

            var iconId = iconIds[index];
            var texture = textureProvider.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty();
            ImGui.Image(texture.Handle, iconSize);

            if (!ImGui.IsItemHovered())
            {
                continue;
            }

            ImGui.SetTooltip($"Icon {iconId}\n{clickHint}\nRight-click to copy the id");
            if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
            {
                pick(iconId);
            }
            else if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            {
                ImGui.SetClipboardText(iconId.ToString());
            }
        }
    }
}
