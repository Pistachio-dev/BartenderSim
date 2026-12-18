using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BartenderSim;

public sealed class RecipeTablet
{
    private const float IconSize = 24f;

    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private int selectedRecipe;

    public RecipeTablet(IngredientBook book, RecipeBook recipes)
    {
        this.book = book;
        this.recipes = recipes;
    }

    public void Draw(float scale)
    {
        ImGui.TextColored(NeonTheme.Neon, "RECIPE TABLET");
        ImGui.Separator();

        var list = recipes.Recipes;
        if (list.Count == 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(NeonTheme.Muted, "No recipes yet. Open Recipes from the toolbar to write some.");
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
        ImGui.TextColored(NeonTheme.Cyan, recipe.Name);
        ImGui.SameLine();
        ImGui.TextColored(NeonTheme.Muted, $"{recipe.Price} gil");
        if (recipe.Notes.Length > 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(NeonTheme.Muted, recipe.Notes);
            ImGui.PopTextWrapPos();
        }

        ImGui.Spacing();
        var iconSize = new Vector2(IconSize * scale);
        var textOffset = (iconSize.Y - ImGui.GetTextLineHeight()) * 0.5f;
        foreach (var part in recipe.Ingredients)
        {
            var record = book.Find(part.IconId);
            var rowStart = ImGui.GetCursorPosY();
            if (record == null)
            {
                ImGui.TextColored(NeonTheme.Fail, $"{part.Count} x missing ingredient ({part.IconId})");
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
            ImGui.TextColored(NeonTheme.Fail, "This recipe has no ingredients yet.");
        }

        DrawGarnish(recipe, iconSize, textOffset);
        ImGui.Spacing();
        ImGui.TextUnformatted($"{BarMenu.Label(recipe.Method)}, {(recipe.OnIce ? "on ice" : "neat")}{(recipe.Rim ? ", rimmed" : string.Empty)}{(recipe.Strain ? ", strained" : string.Empty)}");
        ImGui.TextUnformatted($"Serve in a {BarMenu.Label(recipe.Glass).ToLowerInvariant()}");
    }

    private void DrawGarnish(RecipeEntry recipe, Vector2 iconSize, float textOffset)
    {
        if (!recipe.HasAnyGarnish())
        {
            ImGui.TextColored(NeonTheme.Muted, "No garnish");
            return;
        }

        for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
        {
            var iconId = recipe.GarnishAt(slot);
            if (iconId != BarSession.NoIcon)
            {
                DrawGarnishRow(iconId, iconSize, textOffset);
            }
        }
    }

    private void DrawGarnishRow(uint iconId, Vector2 iconSize, float textOffset)
    {
        var record = book.Find(iconId);
        if (record == null)
        {
            ImGui.TextColored(NeonTheme.Fail, $"Garnish: missing ingredient ({iconId})");
            return;
        }

        var rowStart = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(rowStart + textOffset);
        ImGui.TextColored(NeonTheme.Muted, "Garnish:");
        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart);
        ImGui.Image(book.Texture(record).GetWrapOrEmpty().Handle, iconSize);
        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart + textOffset);
        ImGui.TextColored(BarMenu.FamilyColor(record.Family), record.Entry.Name);
        ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
    }
}
