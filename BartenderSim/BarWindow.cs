using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Dalamud.Utility;

namespace BartenderSim;

public sealed class BarWindow : Window
{
    private const float StationWidth = 360f;
    private const string KofiLabel = "Support me on Ko-fi";
    private const string KofiUrl = "https://ko-fi.com/pistachiodev";
    private const float PreviewWidth = 220f;
    private const float TabletWidth = 380f;
    private const float GlassChoiceSize = 56f;
    private const double MixSeconds = 1.2;
    private const double RevealSeconds = 0.6;
    private const int StyleColorCount = 12;
    private const int MaximumCustomNameLength = 64;
    private const string CustomDrinkPopup = "Name your drink###BartenderSimCustomDrink";
    private const float PantryCellSize = 52f;
    private const float PantryIconInset = 4f;
    private const float ContentIconSize = 26f;
    private const float PourTilt = 0.7f;
    private const uint NoIcon = 0;
    private const int AllFamilies = -2;
    private const float TabletIconSize = 24f;
    private const float GarnishSlotSize = 40f;
    private const float FilterGap = 4f;
    private const float FilterPaddingY = 2f;

    private static readonly int[][] FilterRows =
    [
        [AllFamilies, 0, 1, 2],
        [3, 4, 5, BarMenu.NoFamily],
    ];

    private static readonly Vector4 Night = new(0.06f, 0.05f, 0.1f, 0.97f);
    private static readonly Vector4 Panel = new(0.1f, 0.08f, 0.16f, 1f);
    private static readonly Vector4 Neon = new(1f, 0.3f, 0.65f, 1f);
    private static readonly Vector4 NeonDim = new(0.55f, 0.15f, 0.38f, 1f);
    private static readonly Vector4 Cyan = new(0.35f, 0.95f, 1f, 1f);
    private static readonly Vector4 Muted = new(0.62f, 0.58f, 0.72f, 1f);
    private static readonly Vector4 Fail = new(1f, 0.55f, 0.4f, 1f);

    private readonly ITextureProvider textureProvider;
    private readonly string spriteDirectory;
    private readonly Action<DrinkVerdict> serve;
    private readonly Action toggleIngredients;
    private readonly Action toggleRecipes;
    private readonly Action toggleSettings;
    private readonly SoundPlayer sounds;
    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly List<IngredientRecord> glassContents = new(BarMenu.MaximumPortions);

    private MixMethod method = MixMethod.Build;
    private bool onIce;
    private bool rim;
    private bool strain;
    private IngredientRecord? garnishRecord;
    private GlassKind glass = GlassKind.Tumbler;
    private double mixStartTime = double.NaN;
    private double mixDuration = MixSeconds;
    private bool mixed;
    private RecipeEntry? match;
    private double revealTime;
    private DrinkVerdict? verdict;
    private bool openCustomDrink;
    private string customDrinkName = string.Empty;
    private readonly List<uint> servedIds = new(BarMenu.MaximumPortions);
    private int selectedRecipe;
    private uint draggedIcon = NoIcon;
    private IngredientRecord? draggedRecord;
    private bool hoveringGlass;
    private bool hoveringGarnish;
    private IngredientRecord[]? pantry;
    private IngredientRecord[] shownItems = [];
    private int pantryRevision = -1;
    private int familyFilter = AllFamilies;
    private int page;

    public BarWindow(ITextureProvider textureProvider, IngredientBook book, RecipeBook recipes, string spriteDirectory, Action<DrinkVerdict> serve, Action toggleIngredients, Action toggleRecipes, Action toggleSettings, SoundPlayer sounds)
        : base("Neon Tap###BartenderSimBar")
    {
        this.textureProvider = textureProvider;
        this.book = book;
        this.recipes = recipes;
        this.spriteDirectory = spriteDirectory;
        this.serve = serve;
        this.toggleIngredients = toggleIngredients;
        this.toggleRecipes = toggleRecipes;
        this.toggleSettings = toggleSettings;
        this.sounds = sounds;
        Size = new Vector2(1000, 650);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(880, 590),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void PreDraw()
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

    public override void PostDraw()
    {
        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor(StyleColorCount);
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        if (ImGui.Button("Ingredients"))
        {
            toggleIngredients();
        }

        ImGui.SameLine();
        if (ImGui.Button("Recipes"))
        {
            toggleRecipes();
        }

        ImGui.SameLine();
        if (ImGui.Button("Settings"))
        {
            toggleSettings();
        }

        DrawKofiButton();

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var stationWidth = MathF.Max(StationWidth * scale, ImGui.GetContentRegionAvail().X - ((PreviewWidth + TabletWidth) * scale) - (spacing * 2f));
        if (ImGui.BeginChild("##station", new Vector2(stationWidth, 0), true))
        {
            DrawStation(scale);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##preview", new Vector2(PreviewWidth * scale, 0), true))
        {
            DrawPreview(scale);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##tablet", Vector2.Zero, true))
        {
            DrawRecipeTablet(scale);
        }

        ImGui.EndChild();
        DrawDraggedIcon(scale);
    }

    private void DrawStation(float scale)
    {
        var style = ImGui.GetStyle();
        var preparationHeight = (GlassChoiceSize * scale)
            + (ImGui.GetFrameHeightWithSpacing() * 3f)
            + (GarnishSlotSize * scale) + style.ItemSpacing.Y
            + (ImGui.GetTextLineHeightWithSpacing() * 2f)
            + (style.ItemSpacing.Y * 4f)
            + (style.WindowPadding.Y * 2f);

        var filterRowHeight = ImGui.GetFontSize() + (FilterPaddingY * scale * 2f) + style.ItemSpacing.Y;
        var fixedHeight = ImGui.GetTextLineHeightWithSpacing()
            + (filterRowHeight * FilterRows.Length)
            + style.ItemSpacing.Y
            + ImGui.GetFrameHeight()
            + (style.WindowPadding.Y * 2f);

        var gap = style.ItemSpacing.X * 0.5f;
        var gridWidth = ImGui.GetContentRegionAvail().X - (style.WindowPadding.X * 2f);
        var columns = Math.Max(1, (int)((gridWidth + gap) / ((PantryCellSize * scale) + gap)));
        var cell = ((gridWidth + gap) / columns) - gap;
        var room = ImGui.GetContentRegionAvail().Y - preparationHeight - style.ItemSpacing.Y - fixedHeight;
        var rows = Math.Max(2, (int)((room + gap) / (cell + gap)));
        var pantryHeight = fixedHeight + (rows * (cell + gap));
        const ImGuiWindowFlags PantryFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        if (ImGui.BeginChild("##pantry", new Vector2(0, pantryHeight), true, PantryFlags))
        {
            DrawPantry(columns, rows, cell, gap, scale);
        }

        ImGui.EndChild();

        if (ImGui.BeginChild("##preparation", Vector2.Zero, true))
        {
            DrawPreparation(scale);
        }

        ImGui.EndChild();
    }

    private void DrawPreparation(float scale)
    {
        ImGui.TextColored(Neon, "PREPARATION");
        for (var value = MixMethod.Build; value <= MixMethod.Shake; value++)
        {
            if (value != MixMethod.Build)
            {
                ImGui.SameLine();
            }

            if (ImGui.RadioButton(BarMenu.Label(value), method == value))
            {
                method = value;
                ClearResult();
            }
        }

        if (ImGui.Checkbox("On ice", ref onIce))
        {
            if (onIce)
            {
                sounds.Play(SoundEffect.IceClink);
            }

            ClearResult();
        }

        ImGui.SameLine();
        if (ImGui.Checkbox("Rim", ref rim))
        {
            ClearResult();
        }

        ImGui.SameLine();
        if (ImGui.Checkbox("Strain", ref strain))
        {
            ClearResult();
        }

        DrawGarnishSlot(ImGui.GetCursorPosY(), scale);

        ImGui.TextColored(Neon, "GLASS");
        DrawGlassChoices(scale);
    }

    private static void DrawKofiButton()
    {
        var width = ImGui.CalcTextSize(KofiLabel).X + (ImGui.GetStyle().FramePadding.X * 2f);
        ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX(), ImGui.GetWindowContentRegionMax().X - width));
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(1f, 0.37f, 0.36f, 0.85f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 0.47f, 0.46f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.9f, 0.3f, 0.3f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 1f));
        if (ImGui.Button(KofiLabel))
        {
            Util.OpenLink(KofiUrl);
        }

        ImGui.PopStyleColor(4);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(KofiUrl);
        }
    }

    private void DrawGarnishSlot(float rowStart, float scale)
    {
        var size = new Vector2(GarnishSlotSize * scale);
        ImGui.SetCursorPosY(rowStart + ((size.Y - ImGui.GetTextLineHeight()) * 0.5f));
        ImGui.TextUnformatted("Garnish:");
        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart);
        var topLeft = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##garnishSlot", size);
        var hovered = ImGui.IsItemHovered();
        hoveringGarnish = draggedIcon != NoIcon && ImGui.IsMouseHoveringRect(topLeft, topLeft + size, false);

        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, hoveringGarnish ? 0.14f : 0.05f)), 6f * scale);
        if (garnishRecord != null)
        {
            var inset = new Vector2(PantryIconInset * scale);
            drawList.AddImage(book.Texture(garnishRecord).GetWrapOrEmpty().Handle, topLeft + inset, topLeft + size - inset);
        }

        var frame = hoveringGarnish ? Cyan : NeonDim;
        drawList.AddRect(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(frame), 6f * scale, ImDrawFlags.None, 1.5f * scale);

        if (!hovered || draggedIcon != NoIcon)
        {
            return;
        }

        if (garnishRecord == null)
        {
            ImGui.SetTooltip("Drag an ingredient here to garnish the drink.");
            return;
        }

        ImGui.SetTooltip($"{garnishRecord.Entry.Name}\nRight-click to take it off.");
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            garnishRecord = null;
            ClearResult();
        }
    }

    private void SetGarnish(IngredientRecord item)
    {
        garnishRecord = item;
        PlayGarnishSound(item.Entry.Type);
        ClearResult();
    }

    private void DrawPantry(int columns, int rows, float cell, float gap, float scale)
    {
        EnsurePantry();

        ImGui.TextColored(Neon, "PANTRY");
        ImGui.SameLine();
        ImGui.TextColored(Muted, $"{glassContents.Count} / {BarMenu.MaximumPortions} in the glass");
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
            DrawPantryCell(shownItems[index], topLeft, cell, scale);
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
            DrawFilterButton(family, "All", Cyan, width, scale);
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
        var text = selected ? Night with { W = 1f } : color;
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

    private void DrawPantryCell(IngredientRecord item, Vector2 topLeft, float cell, float scale)
    {
        ImGui.SetCursorScreenPos(topLeft);
        ImGui.PushID((int)item.IconId);
        ImGui.InvisibleButton("##item", new Vector2(cell));
        var hovered = ImGui.IsItemHovered();

        if (ImGui.IsItemActivated())
        {
            draggedIcon = item.IconId;
            draggedRecord = item;
            sounds.Play(item.Entry.Type == IngredientType.Bottled ? SoundEffect.BottlePick : SoundEffect.Grab);
        }

        if (draggedIcon == item.IconId && ImGui.IsItemDeactivated())
        {
            if (hoveringGarnish)
            {
                SetGarnish(item);
            }
            else if (hoveringGlass)
            {
                AddToGlass(item);
            }

            draggedIcon = NoIcon;
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            RemoveFromGlass(item.IconId);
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

        var inset = new Vector2(PantryIconInset * scale);
        var texture = book.Texture(item).GetWrapOrEmpty();
        var tint = draggedIcon == item.IconId ? 0x60FFFFFFu : 0xFFFFFFFFu;
        drawList.AddImage(texture.Handle, topLeft + inset, bottomRight - inset, Vector2.Zero, Vector2.One, tint);

        var inGlass = CountInGlass(item.IconId);
        if (inGlass > 0)
        {
            DrawBadge(drawList, new Vector2(bottomRight.X - (2f * scale), topLeft.Y + (2f * scale)), $"x{inGlass}", scale);
        }

        if (hovered && draggedIcon == NoIcon)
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
        drawList.AddRectFilled(topLeft, bottomRight, ImGui.ColorConvertFloat4ToU32(Neon), 6f * scale);
        drawList.AddText(topLeft + padding, ImGui.ColorConvertFloat4ToU32(Night with { W = 1f }), text);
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
        using (DisabledWhen(page == 0))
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
            var color = index == page ? Cyan : NeonDim;
            drawList.AddCircleFilled(center, dot * (index == page ? 0.6f : 0.45f), ImGui.ColorConvertFloat4ToU32(color));
        }

        ImGui.Dummy(new Vector2(dotsWidth, ImGui.GetFrameHeight()));
        ImGui.SameLine();
        using (DisabledWhen(page >= pageCount - 1))
        {
            if (ImGui.ArrowButton("##next", ImGuiDir.Right))
            {
                page++;
            }
        }
    }

    private void DrawDraggedIcon(float scale)
    {
        if (draggedIcon == NoIcon)
        {
            return;
        }

        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            draggedIcon = NoIcon;
            return;
        }

        var size = PantryCellSize * scale;
        var center = ImGui.GetMousePos();
        var full = glassContents.Count >= BarMenu.MaximumPortions && !hoveringGarnish;
        var tint = full ? 0x70FFFFFFu : 0xF0FFFFFFu;
        var angle = hoveringGlass && !full ? PourTilt : 0f;
        if (draggedRecord == null)
        {
            return;
        }

        var texture = book.Texture(draggedRecord).GetWrapOrEmpty();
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
        for (var index = glassContents.Count - 1; index >= 0; index--)
        {
            var current = FindInPantry(glassContents[index].IconId);
            if (current == null)
            {
                glassContents.RemoveAt(index);
                continue;
            }

            glassContents[index] = current;
        }

        if (garnishRecord != null)
        {
            garnishRecord = FindInPantry(garnishRecord.IconId);
        }

        ClearResult();
        var keptPage = page;
        SetFilter(familyFilter);
        page = keptPage;
    }

    private IngredientRecord? FindInPantry(uint iconId)
    {
        foreach (var record in pantry!)
        {
            if (record.IconId == iconId)
            {
                return record;
            }
        }

        return null;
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

    private void AddToGlass(IngredientRecord item)
    {
        if (glassContents.Count >= BarMenu.MaximumPortions)
        {
            return;
        }

        glassContents.Add(item);
        PlayAddedSound(item.Entry.Type);
        ClearResult();
    }

    private void PlayAddedSound(IngredientType type)
    {
        sounds.Play(type == IngredientType.Bottled ? SoundEffect.Pour : SoundEffect.Plop);
    }

    private void PlayGarnishSound(IngredientType type)
    {
        var effect = type switch
        {
            IngredientType.Bottled => SoundEffect.Pour,
            IngredientType.Chopped => SoundEffect.Chop,
            _ => SoundEffect.Herb,
        };
        sounds.Play(effect);
    }

    private void RemoveFromGlass(uint iconId)
    {
        for (var index = glassContents.Count - 1; index >= 0; index--)
        {
            if (glassContents[index].IconId != iconId)
            {
                continue;
            }

            glassContents.RemoveAt(index);
            ClearResult();
            return;
        }
    }

    private void EmptyGlass()
    {
        glassContents.Clear();
        garnishRecord = null;
        ClearResult();
    }

    private int CountInGlass(uint iconId)
    {
        var count = 0;
        foreach (var item in glassContents)
        {
            if (item.IconId == iconId)
            {
                count++;
            }
        }

        return count;
    }

    private void DrawGlassContents(float scale)
    {
        if (glassContents.Count == 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Muted, "Drag ingredients from the pantry\nonto the glass.");
            ImGui.PopTextWrapPos();
            return;
        }

        var size = new Vector2(ContentIconSize * scale);
        var gap = 3f * scale;
        var width = ImGui.GetContentRegionAvail().X;
        var perRow = Math.Max(1, (int)((width + gap) / (size.X + gap)));
        var start = ImGui.GetCursorScreenPos();
        var removeIcon = NoIcon;
        for (var index = 0; index < glassContents.Count; index++)
        {
            var item = glassContents[index];
            var topLeft = start + new Vector2((index % perRow) * (size.X + gap), (index / perRow) * (size.Y + gap));
            ImGui.SetCursorScreenPos(topLeft);
            ImGui.PushID(index);
            ImGui.InvisibleButton("##content", size);
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"{item.Entry.Name} ({BarMenu.FamilyName(item.Family)})\nRight-click to take it out.");
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                {
                    removeIcon = item.IconId;
                }
            }

            ImGui.PopID();
            var texture = book.Texture(item).GetWrapOrEmpty();
            var drawList = ImGui.GetWindowDrawList();
            drawList.AddImage(texture.Handle, topLeft, topLeft + size);
            drawList.AddRect(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(BarMenu.FamilyColor(item.Family)), 3f * scale);
        }

        var rows = (glassContents.Count + perRow - 1) / perRow;
        ImGui.SetCursorScreenPos(start + new Vector2(0, rows * (size.Y + gap)));
        ImGui.Dummy(Vector2.Zero);
        if (removeIcon != NoIcon)
        {
            RemoveFromGlass(removeIcon);
        }
    }

    private void DrawGlassChoices(float scale)
    {
        var size = new Vector2(GlassChoiceSize * scale);
        for (var value = GlassKind.Tumbler; value <= GlassKind.CocktailCup; value++)
        {
            if (value != GlassKind.Tumbler)
            {
                ImGui.SameLine();
            }

            ImGui.PushID((int)value);
            var topLeft = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton("##glass", size))
            {
                glass = value;
                sounds.Play(SoundEffect.GlassClink);
                ClearResult();
            }

            var hovered = ImGui.IsItemHovered();
            var drawList = ImGui.GetWindowDrawList();
            var frame = glass == value ? Cyan : hovered ? Neon : NeonDim;
            drawList.AddRect(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(frame), 4f * scale, ImDrawFlags.None, 1.5f * scale);
            var texture = textureProvider.GetFromFile(GlassPath(value, false)).GetWrapOrEmpty();
            drawList.AddImage(texture.Handle, topLeft, topLeft + size);
            if (hovered)
            {
                ImGui.SetTooltip(BarMenu.Label(value));
            }

            ImGui.PopID();
        }
    }

    private void DrawPreview(float scale)
    {
        var width = ImGui.GetContentRegionAvail().X;
        var glassSize = new Vector2(width);
        var topLeft = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();

        var total = TotalPortions();
        var isMixing = !double.IsNaN(mixStartTime);
        if (total > 0)
        {
            var liquid = textureProvider.GetFromFile(GlassPath(glass, true)).GetWrapOrEmpty();
            var color = MixColor();
            if (isMixing)
            {
                var pulse = 0.85f + (0.15f * MathF.Sin((float)ImGui.GetTime() * 18f));
                color = new Vector4(color.X * pulse, color.Y * pulse, color.Z * pulse, 1f);
            }

            drawList.AddImage(liquid.Handle, topLeft, topLeft + glassSize, Vector2.Zero, Vector2.One, ImGui.ColorConvertFloat4ToU32(color));
        }

        var art = textureProvider.GetFromFile(GlassPath(glass, false)).GetWrapOrEmpty();
        drawList.AddImage(art.Handle, topLeft, topLeft + glassSize);
        DrawRecipeReveal(drawList, topLeft, glassSize, scale);
        ImGui.Dummy(glassSize);
        var dropFrame = new Vector2(4f * scale);
        hoveringGlass = draggedIcon != NoIcon
            && ImGui.IsMouseHoveringRect(topLeft - dropFrame, topLeft + glassSize + dropFrame, false);
        if (draggedIcon != NoIcon)
        {
            var frameColor = hoveringGlass ? Cyan : NeonDim;
            drawList.AddRect(topLeft - dropFrame, topLeft + glassSize + dropFrame, ImGui.ColorConvertFloat4ToU32(frameColor), 8f * scale, ImDrawFlags.None, 2f * scale);
        }

        DrawGlassContents(scale);
        ImGui.TextColored(Muted, $"{BarMenu.Label(method)}, {(onIce ? "on ice" : "neat")}{(rim ? ", rimmed" : string.Empty)}{(strain ? ", strained" : string.Empty)}, {(garnishRecord == null ? "no garnish" : garnishRecord.Entry.Name.ToLowerInvariant())}");
        DrawFamilyTally(scale);
        ImGui.Spacing();

        if (isMixing)
        {
            var progress = (float)((ImGui.GetTime() - mixStartTime) / mixDuration);
            if (progress >= 1f)
            {
                FinishMix();
            }
            else
            {
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, Neon);
                ImGui.ProgressBar(progress, new Vector2(-1, 0), method == MixMethod.Shake ? "Shaking..." : "Mixing...");
                ImGui.PopStyleColor();
                return;
            }
        }

        if (!mixed)
        {
            using (DisabledWhen(total == 0))
            {
                if (ImGui.Button("Mix", new Vector2(-1, 0)))
                {
                    mixStartTime = ImGui.GetTime();
                    mixDuration = MixSeconds;
                    if (method != MixMethod.Build)
                    {
                        var mixSound = method == MixMethod.Shake ? SoundEffect.Shake : SoundEffect.Stir;
                        mixDuration = Math.Max(MixSeconds, sounds.LengthSeconds(mixSound));
                        sounds.Play(mixSound);
                    }
                }
            }

            if (ImGui.Button("Empty the glass", new Vector2(-1, 0)))
            {
                sounds.Play(SoundEffect.ThrowDrink);
                EmptyGlass();
            }

            return;
        }

        DrawResult(scale);
    }

    private void DrawRecipeReveal(ImDrawListPtr drawList, Vector2 topLeft, Vector2 area, float scale)
    {
        if (!mixed || match == null)
        {
            return;
        }

        var picture = recipes.Picture(match);
        if (picture == null)
        {
            return;
        }

        var progress = Math.Clamp((float)((ImGui.GetTime() - revealTime) / RevealSeconds), 0f, 1f);
        var eased = 1f - ((1f - progress) * (1f - progress));
        var alpha = (uint)(eased * 255f) << 24;
        var backdrop = (uint)(eased * 200f) << 24;
        drawList.AddRectFilled(topLeft, topLeft + area, backdrop | 0x00140A1A, 10f * scale);
        var side = area.X * (0.72f + (0.08f * eased));
        var pictureTopLeft = topLeft + ((area - new Vector2(side)) * 0.5f);
        drawList.AddImage(picture.GetWrapOrEmpty().Handle, pictureTopLeft, pictureTopLeft + new Vector2(side), Vector2.Zero, Vector2.One, alpha | 0x00FFFFFF);
        drawList.AddRect(pictureTopLeft, pictureTopLeft + new Vector2(side), alpha | (ImGui.ColorConvertFloat4ToU32(Cyan) & 0x00FFFFFF), 6f * scale, ImDrawFlags.None, 2f * scale);
    }

    private void DrawResult(float scale)
    {
        if (match != null)
        {
            ImGui.TextColored(Cyan, match.Name);
            ImGui.TextColored(Muted, $"{match.Price} gil");
        }
        else if (verdict != null)
        {
            ImGui.TextColored(Fail, verdict.Recipe?.Name ?? "House mistake");
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Muted, DrinkJudge.PanelNote(verdict));
            ImGui.PopTextWrapPos();
        }

        ImGui.Spacing();
        if (ImGui.Button(match != null ? "Serve" : "Serve anyway", new Vector2(-1, 0)) && verdict != null)
        {
            sounds.Play(SoundEffect.ServeDrink);
            serve(verdict);
            EmptyGlass();
        }

        if (match == null && ImGui.Button("Serve as custom drink", new Vector2(-1, 0)))
        {
            customDrinkName = string.Empty;
            openCustomDrink = true;
        }

        if (ImGui.Button("Pour it out", new Vector2(-1, 0)))
        {
            sounds.Play(SoundEffect.ThrowDrink);
            EmptyGlass();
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
        using (DisabledWhen(name.Length == 0))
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
            sounds.Play(SoundEffect.ServeDrink);
            serve(DrinkJudge.Custom(name));
            EmptyGlass();
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private void DrawFamilyTally(float scale)
    {
        var drawList = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var height = 6f * scale;
        drawList.AddRectFilled(start, start + new Vector2(width, height), ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.08f)), 3f * scale);
        var x = start.X;
        for (var family = BarMenu.NoFamily; family < BarMenu.Ingredients.Length; family++)
        {
            var count = CountOfFamily(family);
            if (count == 0)
            {
                continue;
            }

            var segment = width * count / BarMenu.MaximumPortions;
            drawList.AddRectFilled(new Vector2(x, start.Y), new Vector2(x + segment, start.Y + height), ImGui.ColorConvertFloat4ToU32(BarMenu.FamilyColor(family)), 3f * scale);
            x += segment;
        }

        ImGui.Dummy(new Vector2(width, height));
    }

    private int CountOfFamily(int family)
    {
        var count = 0;
        foreach (var item in glassContents)
        {
            if (item.Family == family)
            {
                count++;
            }
        }

        return count;
    }

    private void DrawRecipeTablet(float scale)
    {
        ImGui.TextColored(Neon, "RECIPE TABLET");
        ImGui.Separator();

        var list = recipes.Recipes;
        if (list.Count == 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Muted, "No recipes yet. Open Recipes from the toolbar to write some.");
            ImGui.PopTextWrapPos();
            return;
        }

        selectedRecipe = Math.Clamp(selectedRecipe, 0, list.Count - 1);
        for (var index = 0; index < list.Count; index++)
        {
            ImGui.PushID(index);
            if (ImGui.Selectable(list[index].Name, index == selectedRecipe))
            {
                selectedRecipe = index;
            }

            ImGui.PopID();
        }

        ImGui.Separator();
        var recipe = list[selectedRecipe];
        ImGui.TextColored(Cyan, recipe.Name);
        ImGui.SameLine();
        ImGui.TextColored(Muted, $"{recipe.Price} gil");
        if (recipe.Notes.Length > 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Muted, recipe.Notes);
            ImGui.PopTextWrapPos();
        }

        ImGui.Spacing();
        var iconSize = new Vector2(TabletIconSize * scale);
        var textOffset = (iconSize.Y - ImGui.GetTextLineHeight()) * 0.5f;
        foreach (var part in recipe.Ingredients)
        {
            var record = book.Find(part.IconId);
            var rowStart = ImGui.GetCursorPosY();
            if (record == null)
            {
                ImGui.TextColored(Fail, $"{part.Count} x missing ingredient ({part.IconId})");
                continue;
            }

            ImGui.Image(book.Texture(record).GetWrapOrEmpty().Handle, iconSize);
            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart + textOffset);
            ImGui.TextColored(BarMenu.FamilyColor(record.Family), $"{part.Count} x {record.Entry.Name}");
            ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
        }

        if (recipe.Ingredients.Count == 0)
        {
            ImGui.TextColored(Fail, "This recipe has no ingredients yet.");
        }

        DrawTabletGarnish(recipe, iconSize, textOffset);
        ImGui.Spacing();
        ImGui.TextUnformatted($"{BarMenu.Label(recipe.Method)}, {(recipe.OnIce ? "on ice" : "neat")}{(recipe.Rim ? ", rimmed" : string.Empty)}{(recipe.Strain ? ", strained" : string.Empty)}");
        ImGui.TextUnformatted($"Serve in a {BarMenu.Label(recipe.Glass).ToLowerInvariant()}");
    }

    private void DrawTabletGarnish(RecipeEntry recipe, Vector2 iconSize, float textOffset)
    {
        if (recipe.GarnishIngredient == NoIcon)
        {
            ImGui.TextColored(Muted, "No garnish");
            return;
        }

        var record = book.Find(recipe.GarnishIngredient);
        if (record == null)
        {
            ImGui.TextColored(Fail, $"Garnish: missing ingredient ({recipe.GarnishIngredient})");
            return;
        }

        var rowStart = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(rowStart + textOffset);
        ImGui.TextColored(Muted, "Garnish:");
        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart);
        ImGui.Image(book.Texture(record).GetWrapOrEmpty().Handle, iconSize);
        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart + textOffset);
        ImGui.TextColored(BarMenu.FamilyColor(record.Family), record.Entry.Name);
        ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
    }

    private void FinishMix()
    {
        mixStartTime = double.NaN;
        mixed = true;
        revealTime = ImGui.GetTime();
        servedIds.Clear();
        foreach (var item in glassContents)
        {
            servedIds.Add(item.IconId);
        }

        verdict = DrinkJudge.Judge(recipes.Recipes, servedIds, garnishRecord?.IconId ?? NoIcon, method, onIce, rim, strain, glass, IngredientName);
        match = verdict.Kind == VerdictKind.Perfect ? verdict.Recipe : null;
        if (match != null)
        {
            sounds.Play(SoundEffect.Victory);
        }
    }

    private string IngredientName(uint iconId)
    {
        return book.Find(iconId)?.Entry.Name ?? "a missing ingredient";
    }

    private void ClearResult()
    {
        mixStartTime = double.NaN;
        mixed = false;
        match = null;
        verdict = null;
    }

    private int TotalPortions()
    {
        return glassContents.Count;
    }

    private Vector4 MixColor()
    {
        if (glassContents.Count == 0)
        {
            return Vector4.One;
        }

        var sum = Vector4.Zero;
        foreach (var item in glassContents)
        {
            sum += BarMenu.FamilyColor(item.Family);
        }

        var color = sum / glassContents.Count;
        return new Vector4(color.X, color.Y, color.Z, 1f);
    }

    private string GlassPath(GlassKind kind, bool liquid)
    {
        var fileName = BarMenu.FileName(kind) + (liquid ? "_liquid.png" : ".png");
        return Path.Combine(spriteDirectory, fileName);
    }

    private static DisabledScope DisabledWhen(bool disabled)
    {
        return new DisabledScope(disabled);
    }

    private readonly ref struct DisabledScope
    {
        private readonly bool disabled;

        public DisabledScope(bool disabled)
        {
            this.disabled = disabled;
            ImGui.BeginDisabled(disabled);
        }

        public void Dispose()
        {
            ImGui.EndDisabled();
        }
    }
}
