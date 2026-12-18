using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class ExportWindow : Window
{
    private const float IconSize = 24f;
    private const int MaximumSearchLength = 64;

    private static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);
    private static readonly Vector4 Success = new(0.45f, 0.9f, 0.55f, 1f);
    private static readonly Vector4 Failure = new(1f, 0.55f, 0.4f, 1f);

    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly IPluginLog log;
    private readonly HashSet<uint> selectedIngredients = new();
    private readonly HashSet<RecipeEntry> selectedRecipes = new();

    private string search = string.Empty;
    private string status = string.Empty;
    private bool statusFailed;

    public ExportWindow(IngredientBook book, RecipeBook recipes, IPluginLog log)
        : base("Export###BartenderSimExport")
    {
        this.book = book;
        this.recipes = recipes;
        this.log = log;
        Size = new Vector2(720, 520);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(520, 320),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(Muted, "Check the ingredients and recipes to share, then copy them to the clipboard as one text code. Pictures are included.");
        ImGui.PopTextWrapPos();

        ImGui.SetNextItemWidth(260f * scale);
        ImGui.InputTextWithHint("##search", "Search names", ref search, MaximumSearchLength);

        var style = ImGui.GetStyle();
        var footerHeight = ImGui.GetFrameHeightWithSpacing() + style.ItemSpacing.Y;
        var columnWidth = (ImGui.GetContentRegionAvail().X - style.ItemSpacing.X) * 0.5f;
        var listHeight = ImGui.GetContentRegionAvail().Y - footerHeight;

        if (ImGui.BeginChild("##ingredients", new Vector2(columnWidth, listHeight), true))
        {
            DrawIngredients(scale);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##recipes", new Vector2(0, listHeight), true))
        {
            DrawRecipes(scale);
        }

        ImGui.EndChild();
        DrawFooter();
    }

    private void DrawIngredients(float scale)
    {
        var records = book.Records;
        ImGui.TextUnformatted($"Ingredients ({CountSelectedIngredients(records)} of {records.Length})");
        if (ImGui.SmallButton("All##ingredients"))
        {
            foreach (var record in records)
            {
                selectedIngredients.Add(record.IconId);
            }
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("None##ingredients"))
        {
            selectedIngredients.Clear();
        }

        ImGui.Separator();
        var iconSize = new Vector2(IconSize * scale);
        var textOffset = (iconSize.Y - ImGui.GetFrameHeight()) * 0.5f;
        foreach (var record in records)
        {
            if (!Matches(record.Entry.Name))
            {
                continue;
            }

            ImGui.PushID((int)record.IconId);
            var rowStart = ImGui.GetCursorPosY();
            ImGui.SetCursorPosY(rowStart + textOffset);
            var selected = selectedIngredients.Contains(record.IconId);
            if (ImGui.Checkbox("##selected", ref selected))
            {
                SetSelected(selectedIngredients, record.IconId, selected);
            }

            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart);
            ImGui.Image(book.Texture(record).GetWrapOrEmpty().Handle, iconSize);
            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart + ((iconSize.Y - ImGui.GetTextLineHeight()) * 0.5f));
            ImGui.TextUnformatted(record.Entry.Name);
            ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
            ImGui.PopID();
        }
    }

    private void DrawRecipes(float scale)
    {
        var list = recipes.Recipes;
        ImGui.TextUnformatted($"Recipes ({CountSelectedRecipes(list)} of {list.Count})");
        if (ImGui.SmallButton("All##recipes"))
        {
            foreach (var recipe in list)
            {
                selectedRecipes.Add(recipe);
            }
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("None##recipes"))
        {
            selectedRecipes.Clear();
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("Check their ingredients"))
        {
            CheckIngredientsOfSelectedRecipes();
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Checks every ingredient and garnish the checked recipes use.");
        }

        ImGui.Separator();
        var iconSize = new Vector2(IconSize * scale);
        var checkboxOffset = (iconSize.Y - ImGui.GetFrameHeight()) * 0.5f;
        var textOffset = (iconSize.Y - ImGui.GetTextLineHeight()) * 0.5f;
        for (var index = 0; index < list.Count; index++)
        {
            var recipe = list[index];
            if (!Matches(recipe.Name))
            {
                continue;
            }

            ImGui.PushID(index);
            var rowStart = ImGui.GetCursorPosY();
            ImGui.SetCursorPosY(rowStart + checkboxOffset);
            var selected = selectedRecipes.Contains(recipe);
            if (ImGui.Checkbox("##selected", ref selected))
            {
                SetSelected(selectedRecipes, recipe, selected);
            }

            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart);
            var picture = recipes.Picture(recipe);
            if (picture != null)
            {
                ImGui.Image(picture.GetWrapOrEmpty().Handle, iconSize);
            }
            else
            {
                ImGui.Dummy(iconSize);
            }

            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart + textOffset);
            ImGui.TextUnformatted(recipe.Name);
            ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
            ImGui.PopID();
        }
    }

    private void DrawFooter()
    {
        var ingredientCount = CountSelectedIngredients(book.Records);
        var recipeCount = CountSelectedRecipes(recipes.Recipes);
        ImGui.BeginDisabled(ingredientCount == 0 && recipeCount == 0);
        if (ImGui.Button("Export to clipboard"))
        {
            ExportToClipboard();
        }

        ImGui.EndDisabled();
        if (status.Length == 0)
        {
            return;
        }

        ImGui.SameLine();
        ImGui.TextColored(statusFailed ? Failure : Success, status);
    }

    private void ExportToClipboard()
    {
        try
        {
            var package = BuildPackage();
            var code = DataEncoder.Encode(package);
            ImGui.SetClipboardText(code);
            status = $"Copied {package.Ingredients.Count} ingredients and {package.Recipes.Count} recipes ({code.Length / 1024f:0.#} KB of text).";
            statusFailed = false;
        }
        catch (Exception exception)
        {
            log.Error(exception, "Could not export ingredients and recipes.");
            status = "The export failed. See /xllog for details.";
            statusFailed = true;
        }
    }

    private ExportPackage BuildPackage()
    {
        var package = new ExportPackage();
        foreach (var record in book.Records)
        {
            if (!selectedIngredients.Contains(record.IconId))
            {
                continue;
            }

            package.Ingredients.Add(new ExportedIngredient
            {
                IconId = record.IconId,
                Entry = record.Entry,
                Picture = ReadPicture(record.ImagePath),
            });
        }

        foreach (var recipe in recipes.Recipes)
        {
            if (!selectedRecipes.Contains(recipe))
            {
                continue;
            }

            package.Recipes.Add(new ExportedRecipe
            {
                Recipe = recipe,
                Picture = ReadPicture(recipe.Picture == null ? null : Path.Combine(recipes.PictureDirectory, recipe.Picture)),
            });
        }

        return package;
    }

    private static byte[]? ReadPicture(string? path)
    {
        return path != null && File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    private void CheckIngredientsOfSelectedRecipes()
    {
        foreach (var recipe in recipes.Recipes)
        {
            if (!selectedRecipes.Contains(recipe))
            {
                continue;
            }

            foreach (var part in recipe.Ingredients)
            {
                if (book.Find(part.IconId) != null)
                {
                    selectedIngredients.Add(part.IconId);
                }
            }

            for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
            {
                var garnish = recipe.GarnishAt(slot);
                if (garnish != 0 && book.Find(garnish) != null)
                {
                    selectedIngredients.Add(garnish);
                }
            }
        }
    }

    private int CountSelectedIngredients(IngredientRecord[] records)
    {
        var count = 0;
        foreach (var record in records)
        {
            if (selectedIngredients.Contains(record.IconId))
            {
                count++;
            }
        }

        return count;
    }

    private int CountSelectedRecipes(List<RecipeEntry> list)
    {
        var count = 0;
        foreach (var recipe in list)
        {
            if (selectedRecipes.Contains(recipe))
            {
                count++;
            }
        }

        return count;
    }

    private bool Matches(string name)
    {
        return search.Length == 0 || name.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private static void SetSelected<T>(HashSet<T> set, T item, bool selected)
    {
        if (selected)
        {
            set.Add(item);
            return;
        }

        set.Remove(item);
    }
}
