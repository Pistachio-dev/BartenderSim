using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class IngredientsWindow : Window
{
    private const float IconSize = 32f;
    private const int MaximumNameLength = 64;
    private const int MaximumTagLength = 256;
    private const string AllCategories = "All categories";

    private static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);
    private static readonly Vector4 Warning = new(1f, 0.55f, 0.4f, 1f);

    private readonly ITextureProvider textureProvider;
    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly PictureEditorWindow pictureEditor;
    private readonly List<string> categories = new();
    private readonly List<string> affectedRecipes = new();

    private string search = string.Empty;
    private string categoryFilter = AllCategories;
    private IngredientRecord[] shown = [];
    private int shownRevision = -1;
    private bool filterChanged = true;
    private int categoriesRevision = -1;
    private IngredientRecord? pendingDelete;

    public IngredientsWindow(ITextureProvider textureProvider, IngredientBook book, RecipeBook recipes, PictureEditorWindow pictureEditor)
        : base("Ingredients###BartenderSimIngredients")
    {
        this.textureProvider = textureProvider;
        this.book = book;
        this.recipes = recipes;
        this.pictureEditor = pictureEditor;
        Size = new Vector2(760, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 300),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var records = book.Records;
        EnsureCategories(records);

        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(Muted, "Names and tags are saved in the plugin's config file. Tags are separated by commas. A category tag (liquor, beer, wine, juice, virgin or garnish) sets its color and filter in Bartender Sim; without one it's listed under Other.");
        ImGui.PopTextWrapPos();

        if (ImGui.Button("New ingredient..."))
        {
            pictureEditor.OpenForNew();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(220f * scale);
        if (ImGui.InputTextWithHint("##search", "Search names and tags", ref search, MaximumNameLength))
        {
            filterChanged = true;
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(200f * scale);
        if (ImGui.BeginCombo("##category", categoryFilter))
        {
            DrawCategoryOption(AllCategories);
            foreach (var category in categories)
            {
                DrawCategoryOption(category);
            }

            ImGui.EndCombo();
        }

        if (filterChanged || shownRevision != book.Revision)
        {
            Refilter(records);
        }

        ImGui.SameLine();
        ImGui.TextColored(Muted, $"{shown.Length} of {records.Length}");

        DrawTable(scale);
        DrawDeleteConfirmation();
    }

    private void DrawCategoryOption(string category)
    {
        if (ImGui.Selectable(category, categoryFilter == category))
        {
            categoryFilter = category;
            filterChanged = true;
        }
    }

    private void DrawTable(float scale)
    {
        const ImGuiTableFlags flags = ImGuiTableFlags.RowBg
            | ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.ScrollY
            | ImGuiTableFlags.Resizable
            | ImGuiTableFlags.SizingStretchProp;

        if (!ImGui.BeginTable("##ingredients", 6, flags, ImGui.GetContentRegionAvail()))
        {
            return;
        }

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Icon", ImGuiTableColumnFlags.WidthFixed, (IconSize * scale) + 4f);
        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthStretch, 1.2f);
        ImGui.TableSetupColumn("Tags", ImGuiTableColumnFlags.WidthStretch, 1.6f);
        ImGui.TableSetupColumn("Category", ImGuiTableColumnFlags.WidthFixed, 90f * scale);
        ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthFixed, 110f * scale);
        ImGui.TableSetupColumn(string.Empty, ImGuiTableColumnFlags.WidthFixed, (ImGui.GetFrameHeight() * 2f) + ImGui.GetStyle().ItemSpacing.X);
        ImGui.TableHeadersRow();

        var rowHeight = MathF.Max(IconSize * scale, ImGui.GetFrameHeight()) + (ImGui.GetStyle().CellPadding.Y * 2f);
        var clipper = ImGui.ImGuiListClipper();
        clipper.Begin(shown.Length, rowHeight);
        while (clipper.Step())
        {
            for (var index = clipper.DisplayStart; index < clipper.DisplayEnd; index++)
            {
                DrawRow(shown[index], scale);
            }
        }

        clipper.End();
        clipper.Destroy();
        ImGui.EndTable();
    }

    private void DrawRow(IngredientRecord record, float scale)
    {
        ImGui.PushID((int)record.IconId);
        ImGui.TableNextRow(ImGuiTableRowFlags.None, IconSize * scale);
        var inputOffset = MathF.Max(0f, ((IconSize * scale) - ImGui.GetFrameHeight()) * 0.5f);

        ImGui.TableNextColumn();
        var texture = book.Texture(record).GetWrapOrEmpty();
        ImGui.Image(texture.Handle, new Vector2(IconSize * scale));
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(record.HasOwnPicture ? $"Your picture\n{record.Category}" : $"Icon {record.IconId}\n{record.Category}");
        }

        ImGui.TableNextColumn();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + inputOffset);
        ImGui.SetNextItemWidth(-1);
        var name = record.Entry.Name;
        if (ImGui.InputText("##name", ref name, MaximumNameLength))
        {
            record.Entry.Name = name;
        }

        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            book.Update(record, record.Entry.Name, record.TagText);
        }

        ImGui.TableNextColumn();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + inputOffset);
        ImGui.SetNextItemWidth(-1);
        var tagText = record.TagText;
        if (ImGui.InputText("##tags", ref tagText, MaximumTagLength))
        {
            record.TagText = tagText;
        }

        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            book.Update(record, record.Entry.Name, record.TagText);
        }

        ImGui.TableNextColumn();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + inputOffset + ImGui.GetStyle().FramePadding.Y);
        if (record.Family == BarMenu.NoFamily)
        {
            ImGui.TextColored(Muted, "Other");
        }
        else
        {
            var family = BarMenu.Ingredients[record.Family];
            ImGui.TextColored(family.Color, family.Name);
        }

        ImGui.TableNextColumn();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + inputOffset);
        DrawTypeCombo(record);

        ImGui.TableNextColumn();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + inputOffset);
        DrawRowActions(record);

        ImGui.PopID();
    }

    private void DrawTypeCombo(IngredientRecord record)
    {
        ImGui.SetNextItemWidth(-1);
        if (!ImGui.BeginCombo("##type", BarMenu.Label(record.Entry.Type)))
        {
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Bottled ingredients pour, chopped ones are cut on the board, the rest are just dropped in.");
            }

            return;
        }

        for (var type = IngredientType.Default; type <= IngredientType.Chopped; type++)
        {
            if (ImGui.Selectable(BarMenu.Label(type), record.Entry.Type == type))
            {
                book.SetType(record, type);
            }
        }

        ImGui.EndCombo();
    }

    private void DrawRowActions(IngredientRecord record)
    {
        var buttonSize = new Vector2(ImGui.GetFrameHeight());
        if (ImGui.Button("P", buttonSize))
        {
            pictureEditor.OpenForReplace(record);
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Edit the picture.");
        }

        ImGui.SameLine();
        if (ImGui.Button("X", buttonSize))
        {
            pendingDelete = record;
            FindAffectedRecipes(record.IconId);
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(record.IsCustom ? "Delete this ingredient." : "Remove this game ingredient from the list.");
        }
    }

    private void DrawDeleteConfirmation()
    {
        const string PopupId = "Delete ingredient?###BartenderSimDeleteIngredient";
        if (pendingDelete != null && !ImGui.IsPopupOpen(PopupId))
        {
            ImGui.OpenPopup(PopupId);
        }

        if (!ImGui.BeginPopupModal(PopupId, ImGuiWindowFlags.AlwaysAutoResize))
        {
            return;
        }

        var record = pendingDelete;
        ImGui.TextUnformatted(DeleteQuestion(record));
        DrawAffectedRecipes();
        if (ImGui.Button("Delete") && record != null)
        {
            book.Delete(record);
            pendingDelete = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine();
        if (ImGui.Button("Keep it"))
        {
            pendingDelete = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private void FindAffectedRecipes(uint iconId)
    {
        affectedRecipes.Clear();
        foreach (var recipe in recipes.Recipes)
        {
            if (recipe.CountOf(iconId) > 0 || recipe.GarnishIngredient == iconId)
            {
                affectedRecipes.Add(recipe.Name);
            }
        }
    }

    private void DrawAffectedRecipes()
    {
        if (affectedRecipes.Count == 0)
        {
            return;
        }

        ImGui.Spacing();
        ImGui.TextColored(Warning, "These recipes will become impossible if this ingredient is removed:");
        foreach (var name in affectedRecipes)
        {
            ImGui.BulletText(name);
        }

        ImGui.Spacing();
    }

    private static string DeleteQuestion(IngredientRecord? record)
    {
        if (record == null)
        {
            return string.Empty;
        }

        return record.IsCustom
            ? $"Delete \"{record.Entry.Name}\" and its picture? This can't be undone."
            : $"Remove \"{record.Entry.Name}\"? This can't be undone.";
    }

    private void EnsureCategories(IngredientRecord[] records)
    {
        if (categoriesRevision == book.Revision)
        {
            return;
        }

        categoriesRevision = book.Revision;
        categories.Clear();

        foreach (var record in records)
        {
            if (!categories.Contains(record.Category))
            {
                categories.Add(record.Category);
            }
        }
    }

    private void Refilter(IngredientRecord[] records)
    {
        filterChanged = false;
        shownRevision = book.Revision;
        var matching = new List<IngredientRecord>();
        foreach (var record in records)
        {
            if (categoryFilter != AllCategories && record.Category != categoryFilter)
            {
                continue;
            }

            if (search.Length > 0
                && !record.Entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                && !record.TagText.Contains(search, StringComparison.OrdinalIgnoreCase)
                && !record.IconId.ToString().Contains(search, StringComparison.Ordinal))
            {
                continue;
            }

            matching.Add(record);
        }

        shown = matching.ToArray();
    }
}
