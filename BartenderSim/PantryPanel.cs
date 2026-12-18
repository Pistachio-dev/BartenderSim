using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BartenderSim;

public sealed class PantryPanel
{
    public const float CellSize = 52f;
    public const float IconInset = 4f;
    private const float PourTilt = 0.7f;
    private const int AllFamilies = -2;
    private const float FilterGap = 4f;
    private const float FilterPaddingY = 2f;

    private static readonly int[][] FilterRows =
    [
        [AllFamilies, 0, 1, 2],
        [3, 4, 5, BarMenu.NoFamily],
    ];

    private readonly IngredientBook book;
    private readonly BarSession session;
    private IngredientRecord[]? pantry;
    private IngredientRecord[] shownItems = [];
    private int pantryRevision = -1;
    private int familyFilter = AllFamilies;
    private int page;

    public PantryPanel(IngredientBook book, BarSession session)
    {
        this.book = book;
        this.session = session;
    }

    public static float FixedHeight(float scale)
    {
        var style = ImGui.GetStyle();
        var filterRowHeight = ImGui.GetFontSize() + (FilterPaddingY * scale * 2f) + style.ItemSpacing.Y;
        return ImGui.GetTextLineHeightWithSpacing()
            + (filterRowHeight * FilterRows.Length)
            + style.ItemSpacing.Y
            + ImGui.GetFrameHeight()
            + (style.WindowPadding.Y * 2f);
    }

    public void Draw(int columns, int rows, float cell, float gap, float scale)
    {
        EnsurePantry();

        ImGui.TextColored(NeonTheme.Neon, "PANTRY");
        ImGui.SameLine();
        ImGui.TextColored(NeonTheme.Muted, $"{session.PortionCount} / {BarMenu.MaximumPortions} in the glass");
        DrawFamilyFilters(scale);
        ImGui.Spacing();

        var pageSize = columns * rows;
        var pageCount = Math.Max(1, (shownItems.Length + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 0, pageCount - 1);

        var gridStart = ImGui.GetCursorScreenPos();
        var gridSize = new Vector2(ImGui.GetContentRegionAvail().X, rows * (cell + gap));
        var first = page * pageSize;
        var last = Math.Min(first + pageSize, shownItems.Length);
        for (var index = first; index < last; index++)
        {
            var slot = index - first;
            var topLeft = gridStart + new Vector2((slot % columns) * (cell + gap), (slot / columns) * (cell + gap));
            DrawCell(shownItems[index], topLeft, cell, scale);
        }

        if (ImGui.IsMouseHoveringRect(gridStart, gridStart + gridSize) && ImGui.IsWindowHovered())
        {
            var wheel = ImGui.GetIO().MouseWheel;
            if (wheel < 0f)
            {
                page = Math.Min(page + 1, pageCount - 1);
            }
            else if (wheel > 0f)
            {
                page = Math.Max(page - 1, 0);
            }
        }

        ImGui.SetCursorScreenPos(gridStart + new Vector2(0, gridSize.Y));
        DrawPager(pageCount, scale);
    }

    public void DrawDraggedIcon(float scale)
    {
        var dragged = session.Dragged;
        if (dragged == null)
        {
            return;
        }

        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            session.EndDrag();
            return;
        }

        var size = CellSize * scale;
        var center = ImGui.GetMousePos();
        var full = session.IsGlassFull && !session.HoveringGarnish;
        var tint = full ? 0x70FFFFFFu : 0xF0FFFFFFu;
        var angle = session.HoveringGlass && !full ? PourTilt : 0f;
        var texture = book.Texture(dragged).GetWrapOrEmpty();
        var halfSize = size * 0.5f;
        var cosine = MathF.Cos(angle);
        var sine = MathF.Sin(angle);
        ImGui.GetForegroundDrawList().AddImageQuad(
            texture.Handle,
            center + Rotate(-halfSize, -halfSize, cosine, sine),
            center + Rotate(halfSize, -halfSize, cosine, sine),
            center + Rotate(halfSize, halfSize, cosine, sine),
            center + Rotate(-halfSize, halfSize, cosine, sine),
            Vector2.Zero,
            Vector2.UnitX,
            Vector2.One,
            Vector2.UnitY,
            tint);
    }

    private static Vector2 Rotate(float x, float y, float cosine, float sine)
    {
        return new Vector2((x * cosine) - (y * sine), (x * sine) + (y * cosine));
    }

    private void DrawFamilyFilters(float scale)
    {
        var gap = FilterGap * scale;
        var width = ImGui.GetContentRegionAvail().X;
        foreach (var row in FilterRows)
        {
            var buttonWidth = (width - (gap * (row.Length - 1))) / row.Length;
            for (var index = 0; index < row.Length; index++)
            {
                if (index > 0)
                {
                    ImGui.SameLine(0f, gap);
                }

                DrawFamilyFilter(row[index], buttonWidth, scale);
            }
        }
    }

    private void DrawFamilyFilter(int family, float width, float scale)
    {
        if (family == AllFamilies)
        {
            DrawFilterButton(family, "All", NeonTheme.Cyan, width, scale);
            return;
        }

        if (family == BarMenu.NoFamily)
        {
            DrawFilterButton(family, "Other", BarMenu.OtherColor, width, scale);
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Ingredients without a category tag");
            }

            return;
        }

        var ingredient = BarMenu.Ingredients[family];
        DrawFilterButton(family, ingredient.Name, ingredient.Color, width, scale);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip($"{ingredient.Name}: {ingredient.Description}");
        }
    }

    private void DrawFilterButton(int family, string label, Vector4 color, float width, float scale)
    {
        var selected = familyFilter == family;
        var fill = selected ? color * new Vector4(0.75f, 0.75f, 0.75f, 1f) : new Vector4(1f, 1f, 1f, 0.06f);
        var text = selected ? NeonTheme.Night with { W = 1f } : color;
        ImGui.PushID(family + 10);
        ImGui.PushStyleColor(ImGuiCol.Button, fill);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, color * new Vector4(1f, 1f, 1f, 0.55f));
        ImGui.PushStyleColor(ImGuiCol.Text, text);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6f * scale, FilterPaddingY * scale));
        if (ImGui.Button(label, new Vector2(width, 0f)))
        {
            SetFilter(family);
        }

        ImGui.PopStyleVar();
        ImGui.PopStyleColor(3);
        ImGui.PopID();
    }

    private void DrawCell(IngredientRecord item, Vector2 topLeft, float cell, float scale)
    {
        ImGui.SetCursorScreenPos(topLeft);
        ImGui.PushID((int)item.IconId);
        ImGui.InvisibleButton("##item", new Vector2(cell));
        var hovered = ImGui.IsItemHovered();

        if (ImGui.IsItemActivated())
        {
            session.StartDrag(item);
        }

        if (session.IsDraggingItem(item.IconId) && ImGui.IsItemDeactivated())
        {
            session.Drop(item);
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            session.RemoveFromGlass(item.IconId);
        }

        var drawList = ImGui.GetWindowDrawList();
        var familyColor = BarMenu.FamilyColor(item.Family);
        var slotColor = hovered ? new Vector4(1f, 1f, 1f, 0.14f) : new Vector4(1f, 1f, 1f, 0.05f);
        var bottomRight = topLeft + new Vector2(cell);
        drawList.AddRectFilled(topLeft, bottomRight, ImGui.ColorConvertFloat4ToU32(slotColor), 8f * scale);
        drawList.AddRectFilled(
            new Vector2(topLeft.X + (8f * scale), bottomRight.Y - (3f * scale)),
            new Vector2(bottomRight.X - (8f * scale), bottomRight.Y - (1f * scale)),
            ImGui.ColorConvertFloat4ToU32(familyColor),
            1f * scale);

        var inset = new Vector2(IconInset * scale);
        var texture = book.Texture(item).GetWrapOrEmpty();
        var tint = session.IsDraggingItem(item.IconId) ? 0x60FFFFFFu : 0xFFFFFFFFu;
        drawList.AddImage(texture.Handle, topLeft + inset, bottomRight - inset, Vector2.Zero, Vector2.One, tint);

        var inGlass = session.CountInGlass(item.IconId);
        if (inGlass > 0)
        {
            DrawBadge(drawList, new Vector2(bottomRight.X - (2f * scale), topLeft.Y + (2f * scale)), $"x{inGlass}", scale);
        }

        if (hovered && !session.IsDragging)
        {
            ImGui.SetTooltip($"{item.Entry.Name}\n{item.TagText}\nDrag it onto the glass to add a portion.\nRight-click to take one back.");
        }

        ImGui.PopID();
    }

    private static void DrawBadge(ImDrawListPtr drawList, Vector2 topRight, string text, float scale)
    {
        var textSize = ImGui.CalcTextSize(text);
        var padding = new Vector2(4f * scale, 1f * scale);
        var topLeft = new Vector2(topRight.X - textSize.X - (padding.X * 2f), topRight.Y);
        var bottomRight = new Vector2(topRight.X, topRight.Y + textSize.Y + (padding.Y * 2f));
        drawList.AddRectFilled(topLeft, bottomRight, ImGui.ColorConvertFloat4ToU32(NeonTheme.Neon), 6f * scale);
        drawList.AddText(topLeft + padding, ImGui.ColorConvertFloat4ToU32(NeonTheme.Night with { W = 1f }), text);
    }

    private void DrawPager(int pageCount, float scale)
    {
        var arrowWidth = ImGui.GetFrameHeight();
        var dot = 7f * scale;
        var dotGap = 6f * scale;
        var dotsWidth = (pageCount * dot) + ((pageCount - 1) * dotGap);
        var totalWidth = dotsWidth + (arrowWidth * 2f) + (ImGui.GetStyle().ItemSpacing.X * 2f);
        var startX = ImGui.GetCursorPosX() + MathF.Max(0f, (ImGui.GetContentRegionAvail().X - totalWidth) * 0.5f);

        ImGui.SetCursorPosX(startX);
        using (NeonTheme.DisabledWhen(page == 0))
        {
            if (ImGui.ArrowButton("##previous", ImGuiDir.Left))
            {
                page--;
            }
        }

        ImGui.SameLine();
        var dotsStart = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        var centerY = dotsStart.Y + (ImGui.GetFrameHeight() * 0.5f);
        for (var index = 0; index < pageCount; index++)
        {
            var center = new Vector2(dotsStart.X + (index * (dot + dotGap)) + (dot * 0.5f), centerY);
            var color = index == page ? NeonTheme.Cyan : NeonTheme.NeonDim;
            drawList.AddCircleFilled(center, dot * (index == page ? 0.6f : 0.45f), ImGui.ColorConvertFloat4ToU32(color));
        }

        ImGui.Dummy(new Vector2(dotsWidth, ImGui.GetFrameHeight()));
        ImGui.SameLine();
        using (NeonTheme.DisabledWhen(page >= pageCount - 1))
        {
            if (ImGui.ArrowButton("##next", ImGuiDir.Right))
            {
                page++;
            }
        }
    }

    private void EnsurePantry()
    {
        if (pantry != null && pantryRevision == book.Revision)
        {
            return;
        }

        pantryRevision = book.Revision;
        var items = new List<IngredientRecord>();
        items.AddRange(book.Records);
        pantry = items.ToArray();
        session.Reconcile(pantry);

        var keptPage = page;
        SetFilter(familyFilter);
        page = keptPage;
    }

    private void SetFilter(int family)
    {
        familyFilter = family;
        page = 0;
        if (pantry == null)
        {
            return;
        }

        if (family == AllFamilies)
        {
            shownItems = pantry;
            return;
        }

        var matching = new List<IngredientRecord>();
        foreach (var item in pantry)
        {
            if (item.Family == family)
            {
                matching.Add(item);
            }
        }

        shownItems = matching.ToArray();
    }
}
