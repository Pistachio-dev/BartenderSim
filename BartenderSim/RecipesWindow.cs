using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace BartenderSim;

public sealed class RecipesWindow : Window
{
    private const float ListWidth = 220f;
    private const float RowIconSize = 32f;
    private const float PickerIconSize = 44f;
    private const float PictureSize = 96f;
    private const int MaximumNameLength = 64;
    private const int MaximumNotesLength = 512;
    private const int MaximumSearchLength = 64;
    private const string AddIngredientPopup = "Add ingredients###BartenderSimRecipeIngredients";
    private const string GarnishPopup = "Choose a garnish###BartenderSimRecipeGarnish";
    private const string DeleteRecipePopup = "Delete recipe?###BartenderSimDeleteRecipe";

    private static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);
    private static readonly Vector4 Problem = new(1f, 0.55f, 0.4f, 1f);

    private readonly IngredientBook ingredients;
    private readonly RecipeBook recipes;
    private readonly PictureEditorWindow pictureEditor;

    private RecipeEntry? selected;
    private RecipeEntry? pendingDelete;
    private bool openPicker;
    private bool openGarnishPicker;
    private int garnishSlot;
    private string pickerSearch = string.Empty;

    public RecipesWindow(IngredientBook ingredients, RecipeBook recipes, PictureEditorWindow pictureEditor)
        : base("Recipes###BartenderSimRecipes")
    {
        this.ingredients = ingredients;
        this.recipes = recipes;
        this.pictureEditor = pictureEditor;
        Size = new Vector2(820, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(640, 400),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var list = recipes.Recipes;
        if (selected != null && !list.Contains(selected))
        {
            selected = null;
        }

        selected ??= list.Count > 0 ? list[0] : null;

        if (ImGui.BeginChild("##recipeList", new Vector2(ListWidth * scale, 0), true))
        {
            DrawRecipeList(list);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##recipeEditor", Vector2.Zero, true))
        {
            if (selected == null)
            {
                ImGui.TextColored(Muted, "No recipe selected. Click New to write one.");
            }
            else
            {
                DrawEditor(selected, scale);
            }
        }

        ImGui.EndChild();
        DrawIngredientPicker(scale);
        DrawDeleteConfirmation();
    }

    private void DrawRecipeList(List<RecipeEntry> list)
    {
        if (ImGui.Button("New"))
        {
            selected = recipes.Add();
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(selected == null);
        if (ImGui.Button("Copy") && selected != null)
        {
            selected = recipes.Duplicate(selected);
        }

        ImGui.SameLine();
        if (ImGui.Button("Delete") && selected != null)
        {
            pendingDelete = selected;
        }

        ImGui.SameLine();
        if (ImGui.ArrowButton("##up", ImGuiDir.Up) && selected != null)
        {
            recipes.Move(selected, -1);
        }

        ImGui.SameLine();
        if (ImGui.ArrowButton("##down", ImGuiDir.Down) && selected != null)
        {
            recipes.Move(selected, 1);
        }

        ImGui.EndDisabled();
        ImGui.Separator();

        for (var index = 0; index < list.Count; index++)
        {
            var recipe = list[index];
            ImGui.PushID(index);
            var problem = RecipeProblem(recipe);
            if (problem != null)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Problem);
            }

            if (ImGui.Selectable(recipe.Name.Length > 0 ? recipe.Name : "(no name)", recipe == selected))
            {
                selected = recipe;
            }

            if (problem != null)
            {
                ImGui.PopStyleColor();
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip(problem);
                }
            }

            ImGui.PopID();
        }
    }

    private void DrawEditor(RecipeEntry recipe, float scale)
    {
        var fieldWidth = MathF.Min(360f * scale, ImGui.GetContentRegionAvail().X - (90f * scale));

        var name = recipe.Name;
        ImGui.SetNextItemWidth(fieldWidth);
        if (ImGui.InputText("Name", ref name, MaximumNameLength))
        {
            recipe.Name = name;
        }

        SaveWhenEdited();

        var price = recipe.Price;
        ImGui.SetNextItemWidth(140f * scale);
        if (ImGui.InputInt("Price (gil)", ref price, 10))
        {
            recipe.Price = Math.Max(0, price);
        }

        SaveWhenEdited();

        var notes = recipe.Notes;
        if (ImGui.InputTextMultiline("Notes", ref notes, MaximumNotesLength, new Vector2(fieldWidth, ImGui.GetTextLineHeight() * 3f)))
        {
            recipe.Notes = notes;
        }

        SaveWhenEdited();

        ImGui.Separator();
        DrawPicture(recipe, scale);
        ImGui.Separator();
        DrawPreparation(recipe, scale);
        ImGui.Separator();
        DrawIngredients(recipe, scale);
        ImGui.Separator();
        DrawGarnish(recipe, scale);
    }

    private void DrawGarnish(RecipeEntry recipe, float scale)
    {
        ImGui.TextUnformatted("Garnish");
        if (!recipe.HasAnyGarnish())
        {
            ImGui.SameLine();
            ImGui.TextColored(Muted, "None. The drink is served with empty garnish slots.");
        }

        for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
        {
            ImGui.PushID(slot);
            DrawGarnishSlot(recipe, slot, scale);
            ImGui.PopID();
        }
    }

    private void DrawGarnishSlot(RecipeEntry recipe, int slot, float scale)
    {
        var iconId = recipe.GarnishAt(slot);
        if (iconId == 0)
        {
            var label = slot switch
            {
                0 => "Choose a garnish...",
                1 => "Choose a second garnish...",
                _ => "Choose a third garnish...",
            };
            if (ImGui.Button(label))
            {
                garnishSlot = slot;
                openGarnishPicker = true;
            }

            return;
        }

        var iconSize = new Vector2(RowIconSize * scale);
        var textOffset = (iconSize.Y - ImGui.GetFrameHeight()) * 0.5f;
        var rowStart = ImGui.GetCursorPosY();
        var record = ingredients.Find(iconId);
        if (record != null)
        {
            ImGui.Image(ingredients.Texture(record).GetWrapOrEmpty().Handle, iconSize);
        }
        else
        {
            ImGui.Dummy(iconSize);
        }

        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart + textOffset + ImGui.GetStyle().FramePadding.Y);
        if (record != null)
        {
            ImGui.TextColored(BarMenu.FamilyColor(record.Family), record.Entry.Name);
        }
        else
        {
            ImGui.TextColored(Problem, $"Missing ingredient ({iconId})");
        }

        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart + textOffset);
        if (ImGui.Button("Change##garnish"))
        {
            garnishSlot = slot;
            openGarnishPicker = true;
        }

        ImGui.SameLine();
        ImGui.SetCursorPosY(rowStart + textOffset);
        if (ImGui.Button("Remove##garnish"))
        {
            recipe.SetGarnishAt(slot, 0);
            recipes.Save();
        }

        ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
    }

    private void DrawPicture(RecipeEntry recipe, float scale)
    {
        var size = new Vector2(PictureSize * scale);
        var topLeft = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(topLeft, topLeft + size, 0xFF1E1A24, 6f * scale);
        var picture = recipes.Picture(recipe);
        if (picture != null)
        {
            drawList.AddImage(picture.GetWrapOrEmpty().Handle, topLeft, topLeft + size);
        }

        ImGui.Dummy(size);
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextUnformatted("Picture");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(Muted, "Shown in Bartender Sim when this drink is mixed correctly.");
        ImGui.PopTextWrapPos();
        if (ImGui.Button(picture == null ? "Choose a picture..." : "Change the picture..."))
        {
            pictureEditor.OpenForRecipe(recipe);
        }

        if (picture != null)
        {
            ImGui.SameLine();
            if (ImGui.Button("Remove the picture"))
            {
                recipes.RemovePicture(recipe);
            }
        }

        ImGui.EndGroup();
    }

    private void DrawPreparation(RecipeEntry recipe, float scale)
    {
        ImGui.TextUnformatted("Preparation");
        for (var value = MixMethod.Build; value <= MixMethod.Shake; value++)
        {
            if (value != MixMethod.Build)
            {
                ImGui.SameLine();
            }

            if (ImGui.RadioButton(BarMenu.Label(value), recipe.Method == value))
            {
                recipe.Method = value;
                recipes.Save();
            }
        }

        ImGui.SameLine(0f, 20f * scale);
        var onIce = recipe.OnIce;
        if (ImGui.Checkbox("On ice", ref onIce))
        {
            recipe.OnIce = onIce;
            recipes.Save();
        }

        ImGui.SameLine();
        var rim = recipe.Rim;
        if (ImGui.Checkbox("Rim", ref rim))
        {
            recipe.Rim = rim;
            recipes.Save();
        }

        ImGui.SameLine();
        var strain = recipe.Strain;
        if (ImGui.Checkbox("Strain", ref strain))
        {
            recipe.Strain = strain;
            recipes.Save();
        }

        ImGui.SameLine(0f, 20f * scale);
        ImGui.SetNextItemWidth(160f * scale);
        if (ImGui.BeginCombo("Glass", BarMenu.Label(recipe.Glass)))
        {
            for (var value = GlassKind.Tumbler; value <= GlassKind.CoffeeCup; value++)
            {
                if (ImGui.Selectable(BarMenu.Label(value), recipe.Glass == value))
                {
                    recipe.Glass = value;
                    recipes.Save();
                }
            }

            ImGui.EndCombo();
        }
    }

    private void DrawIngredients(RecipeEntry recipe, float scale)
    {
        var total = recipe.TotalPortions();
        ImGui.TextUnformatted("Ingredients");
        ImGui.SameLine();
        ImGui.TextColored(total > BarMenu.MaximumPortions ? Problem : Muted, $"{total} / {BarMenu.MaximumPortions} portions");
        ImGui.SameLine();
        if (ImGui.Button("Add ingredients..."))
        {
            openPicker = true;
        }

        var problem = RecipeProblem(recipe);
        if (problem != null)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Problem, problem);
            ImGui.PopTextWrapPos();
        }

        var iconSize = new Vector2(RowIconSize * scale);
        var textOffset = (iconSize.Y - ImGui.GetFrameHeight()) * 0.5f;
        RecipeIngredient? remove = null;
        for (var index = 0; index < recipe.Ingredients.Count; index++)
        {
            var part = recipe.Ingredients[index];
            var record = ingredients.Find(part.IconId);
            ImGui.PushID(index);
            var rowStart = ImGui.GetCursorPosY();

            if (record != null)
            {
                ImGui.Image(ingredients.Texture(record).GetWrapOrEmpty().Handle, iconSize);
            }
            else
            {
                ImGui.Dummy(iconSize);
            }

            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart + textOffset);
            ImGui.SetNextItemWidth(110f * scale);
            var count = part.Count;
            if (ImGui.InputInt("##count", ref count, 1))
            {
                part.Count = Math.Clamp(count, 1, BarMenu.MaximumPortions);
                recipes.Save();
            }

            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart + textOffset + ImGui.GetStyle().FramePadding.Y);
            if (record != null)
            {
                ImGui.TextColored(BarMenu.FamilyColor(record.Family), record.Entry.Name);
            }
            else
            {
                ImGui.TextColored(Problem, $"Missing ingredient ({part.IconId})");
            }

            ImGui.SameLine();
            ImGui.SetCursorPosY(rowStart + textOffset);
            if (ImGui.Button("Remove"))
            {
                remove = part;
            }

            ImGui.SetCursorPosY(rowStart + iconSize.Y + ImGui.GetStyle().ItemSpacing.Y);
            ImGui.PopID();
        }

        if (remove != null)
        {
            recipe.Ingredients.Remove(remove);
            recipes.Save();
        }
    }

    private void DrawIngredientPicker(float scale)
    {
        DrawPicker(AddIngredientPopup, ref openPicker, false, "Click to add a portion, right-click to take one away.", scale);
        DrawPicker(GarnishPopup, ref openGarnishPicker, true, "Click an ingredient to use it as the garnish.", scale);
    }

    private void DrawPicker(string popupId, ref bool open, bool garnish, string hint, float scale)
    {
        if (open)
        {
            open = false;
            ImGui.OpenPopup(popupId);
        }

        ImGui.SetNextWindowSize(new Vector2(640f * scale, 460f * scale), ImGuiCond.Appearing);
        if (!ImGui.BeginPopupModal(popupId))
        {
            return;
        }

        var recipe = selected;
        ImGui.SetNextItemWidth(240f * scale);
        ImGui.InputTextWithHint("##pickerSearch", "Search names and tags", ref pickerSearch, MaximumSearchLength);
        ImGui.SameLine();
        ImGui.TextColored(Muted, hint);

        var gridHeight = ImGui.GetContentRegionAvail().Y - ImGui.GetFrameHeightWithSpacing();
        var chosen = false;
        if (ImGui.BeginChild("##pickerGrid", new Vector2(0, gridHeight), true) && recipe != null)
        {
            chosen = DrawPickerGrid(recipe, garnish, scale);
        }

        if (chosen)
        {
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndChild();
        if (ImGui.Button("Done"))
        {
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private bool DrawPickerGrid(RecipeEntry recipe, bool garnish, float scale)
    {
        var chosen = false;
        var cell = new Vector2(PickerIconSize * scale);
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var columns = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + spacing) / (cell.X + spacing)));
        var drawn = 0;
        foreach (var record in ingredients.Records)
        {
            if (pickerSearch.Length > 0
                && !record.Entry.Name.Contains(pickerSearch, StringComparison.OrdinalIgnoreCase)
                && !record.TagText.Contains(pickerSearch, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (drawn % columns != 0)
            {
                ImGui.SameLine();
            }

            drawn++;
            ImGui.PushID((int)record.IconId);
            var topLeft = ImGui.GetCursorScreenPos();
            ImGui.InvisibleButton("##pick", cell);
            var drawList = ImGui.GetWindowDrawList();
            drawList.AddImage(ingredients.Texture(record).GetWrapOrEmpty().Handle, topLeft, topLeft + cell);

            var count = garnish ? (recipe.GarnishAt(garnishSlot) == record.IconId ? 1 : 0) : recipe.CountOf(record.IconId);
            if (garnish && count > 0)
            {
                drawList.AddRect(topLeft, topLeft + cell, ImGui.ColorConvertFloat4ToU32(BarMenu.FamilyColor(record.Family)), 4f * scale, ImDrawFlags.None, 2f * scale);
            }
            else if (count > 0)
            {
                drawList.AddRect(topLeft, topLeft + cell, ImGui.ColorConvertFloat4ToU32(BarMenu.FamilyColor(record.Family)), 4f * scale, ImDrawFlags.None, 2f * scale);
                var label = $"x{count}";
                var labelSize = ImGui.CalcTextSize(label);
                var labelTopLeft = new Vector2(topLeft.X + cell.X - labelSize.X - (3f * scale), topLeft.Y + (1f * scale));
                drawList.AddRectFilled(labelTopLeft - new Vector2(2f * scale, 0f), labelTopLeft + labelSize + new Vector2(2f * scale, 0f), 0xCC000000, 3f * scale);
                drawList.AddText(labelTopLeft, 0xFFFFFFFF, label);
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"{record.Entry.Name}\n{record.TagText}");
                if (garnish)
                {
                    if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                    {
                        recipe.SetGarnishAt(garnishSlot, record.IconId);
                        recipes.Save();
                        chosen = true;
                    }
                }
                else if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                {
                    ChangeCount(recipe, record.IconId, 1);
                }
                else if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
                {
                    ChangeCount(recipe, record.IconId, -1);
                }
            }

            ImGui.PopID();
        }

        if (drawn == 0)
        {
            ImGui.TextColored(Muted, "No ingredients match that search.");
        }

        return chosen;
    }

    private void ChangeCount(RecipeEntry recipe, uint iconId, int change)
    {
        foreach (var part in recipe.Ingredients)
        {
            if (part.IconId != iconId)
            {
                continue;
            }

            part.Count = Math.Min(part.Count + change, BarMenu.MaximumPortions);
            if (part.Count <= 0)
            {
                recipe.Ingredients.Remove(part);
            }

            recipes.Save();
            return;
        }

        if (change > 0)
        {
            recipe.Ingredients.Add(new RecipeIngredient { IconId = iconId, Count = 1 });
            recipes.Save();
        }
    }

    private void DrawDeleteConfirmation()
    {
        if (pendingDelete != null && !ImGui.IsPopupOpen(DeleteRecipePopup))
        {
            ImGui.OpenPopup(DeleteRecipePopup);
        }

        if (!ImGui.BeginPopupModal(DeleteRecipePopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            return;
        }

        var recipe = pendingDelete;
        ImGui.TextUnformatted(recipe == null ? string.Empty : $"Delete the recipe \"{recipe.Name}\"? This can't be undone.");
        if (ImGui.Button("Delete") && recipe != null)
        {
            recipes.Delete(recipe);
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

    private string? RecipeProblem(RecipeEntry recipe)
    {
        if (recipe.Ingredients.Count == 0)
        {
            return "This recipe has no ingredients, so it can't be made.";
        }

        if (recipe.TotalPortions() > BarMenu.MaximumPortions)
        {
            return $"This needs more than {BarMenu.MaximumPortions} portions, which won't fit in a glass.";
        }

        foreach (var part in recipe.Ingredients)
        {
            if (ingredients.Find(part.IconId) == null)
            {
                return "One of its ingredients no longer exists.";
            }
        }

        for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
        {
            var garnish = recipe.GarnishAt(slot);
            if (garnish != 0 && ingredients.Find(garnish) == null)
            {
                return "One of its garnishes no longer exists.";
            }
        }

        foreach (var other in recipes.Recipes)
        {
            if (other == recipe)
            {
                break;
            }

            if (SameDrink(other, recipe))
            {
                return $"Same ingredients and preparation as \"{other.Name}\", which comes first, so this one is never served.";
            }
        }

        return null;
    }

    private static bool SameDrink(RecipeEntry first, RecipeEntry second)
    {
        if (first.Method != second.Method || first.OnIce != second.OnIce || first.Rim != second.Rim || first.Strain != second.Strain || !first.HasSameGarnishes(second) || first.Glass != second.Glass)
        {
            return false;
        }

        if (first.TotalPortions() != second.TotalPortions() || first.Ingredients.Count != second.Ingredients.Count)
        {
            return false;
        }

        foreach (var part in first.Ingredients)
        {
            if (second.CountOf(part.IconId) != part.Count)
            {
                return false;
            }
        }

        return true;
    }

    private void SaveWhenEdited()
    {
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            recipes.Save();
        }
    }
}
