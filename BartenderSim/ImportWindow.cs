using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class ImportWindow : Window, IDisposable
{
    private const float IconSize = 28f;
    private const ImGuiTableFlags TableFlags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.SizingFixedFit;

    private static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);
    private static readonly Vector4 Success = new(0.45f, 0.9f, 0.55f, 1f);
    private static readonly Vector4 Warning = new(1f, 0.8f, 0.35f, 1f);
    private static readonly Vector4 Failure = new(1f, 0.55f, 0.4f, 1f);

    private readonly ITextureProvider textureProvider;
    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly IPluginLog log;

    private ImportPlan? plan;
    private string message = string.Empty;
    private bool messageFailed;

    public ImportWindow(ITextureProvider textureProvider, IngredientBook book, RecipeBook recipes, IPluginLog log)
        : base("Import###BartenderSimImport")
    {
        this.textureProvider = textureProvider;
        this.book = book;
        this.recipes = recipes;
        this.log = log;
        Size = new Vector2(720, 540);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(520, 320),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public void OpenFromClipboard()
    {
        ReadClipboard();
        IsOpen = true;
    }

    public override void OnClose()
    {
        ClearPlan();
        message = string.Empty;
    }

    public void Dispose()
    {
        ClearPlan();
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        if (ImGui.Button("Read the clipboard again"))
        {
            ReadClipboard();
        }

        if (message.Length > 0)
        {
            ImGui.SameLine();
            ImGui.TextColored(messageFailed ? Failure : Success, message);
        }

        if (plan == null)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(Muted, "Copy a code from someone's Export window, then press the button above.");
            ImGui.PopTextWrapPos();
            return;
        }

        var footerHeight = ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y;
        if (ImGui.BeginChild("##importList", new Vector2(0, ImGui.GetContentRegionAvail().Y - footerHeight), true))
        {
            DrawIngredients(plan, scale);
            ImGui.Spacing();
            DrawRecipes(plan, scale);
        }

        ImGui.EndChild();

        if (ImGui.Button("Import"))
        {
            Apply(plan);
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            IsOpen = false;
        }
    }

    private void DrawIngredients(ImportPlan current, float scale)
    {
        ImGui.TextUnformatted($"Ingredients ({current.Ingredients.Count})");
        if (current.Ingredients.Count == 0)
        {
            ImGui.TextColored(Muted, "None in this code.");
            return;
        }

        if (!ImGui.BeginTable("##ingredients", 3, TableFlags))
        {
            return;
        }

        ImGui.TableSetupColumn("##picture", ImGuiTableColumnFlags.WidthFixed, IconSize * scale);
        ImGui.TableSetupColumn("##name", ImGuiTableColumnFlags.WidthFixed, 200f * scale);
        ImGui.TableSetupColumn("##outcome", ImGuiTableColumnFlags.WidthStretch);
        for (var index = 0; index < current.Ingredients.Count; index++)
        {
            var row = current.Ingredients[index];
            ImGui.PushID(index);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            DrawIngredientPicture(row, scale);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(row.Source.Entry.Name);
            ImGui.TableNextColumn();
            DrawIngredientOutcome(row);
            ImGui.PopID();
        }

        ImGui.EndTable();
    }

    private void DrawIngredientPicture(ImportedIngredientRow row, float scale)
    {
        var size = new Vector2(IconSize * scale);
        if (row.Texture is { IsCompletedSuccessfully: true } texture)
        {
            ImGui.Image(texture.Result.Handle, size);
            return;
        }

        if (!IngredientBook.IsCustomId(row.Source.IconId))
        {
            ImGui.Image(textureProvider.GetFromGameIcon(new GameIconLookup(row.Source.IconId)).GetWrapOrEmpty().Handle, size);
            return;
        }

        ImGui.Dummy(size);
    }

    private static void DrawIngredientOutcome(ImportedIngredientRow row)
    {
        if (row.Unavailable)
        {
            ImGui.TextColored(Failure, "Can't be imported: its picture is missing.");
            return;
        }

        if (row.SameIcon != null)
        {
            ImGui.TextColored(Muted, $"Already in your pantry as {row.SameIcon.Entry.Name}.");
            return;
        }

        if (row.SameName == null)
        {
            ImGui.TextColored(Success, "New");
            return;
        }

        ImGui.TextColored(Warning, "You already have an ingredient with this name.");
        if (ImGui.RadioButton("Use yours", row.Choice == IngredientChoice.UseExisting))
        {
            row.Choice = IngredientChoice.UseExisting;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Imported recipes will use your ingredient instead.");
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("Keep both", row.Choice == IngredientChoice.KeepBoth))
        {
            row.Choice = IngredientChoice.KeepBoth;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip($"Adds it as \"{row.Source.Entry.Name}{ImportPlan.ImportedSuffix}\". Imported recipes will use it.");
        }
    }

    private void DrawRecipes(ImportPlan current, float scale)
    {
        ImGui.TextUnformatted($"Recipes ({current.Recipes.Count})");
        if (current.Recipes.Count == 0)
        {
            ImGui.TextColored(Muted, "None in this code.");
            return;
        }

        if (!ImGui.BeginTable("##recipes", 3, TableFlags))
        {
            return;
        }

        ImGui.TableSetupColumn("##picture", ImGuiTableColumnFlags.WidthFixed, IconSize * scale);
        ImGui.TableSetupColumn("##name", ImGuiTableColumnFlags.WidthFixed, 200f * scale);
        ImGui.TableSetupColumn("##outcome", ImGuiTableColumnFlags.WidthStretch);
        for (var index = 0; index < current.Recipes.Count; index++)
        {
            var row = current.Recipes[index];
            ImGui.PushID(1000 + index);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            var size = new Vector2(IconSize * scale);
            if (row.Texture is { IsCompletedSuccessfully: true } texture)
            {
                ImGui.Image(texture.Result.Handle, size);
            }
            else
            {
                ImGui.Dummy(size);
            }

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(row.Source.Recipe.Name);
            ImGui.TableNextColumn();
            DrawRecipeOutcome(row);
            ImGui.PopID();
        }

        ImGui.EndTable();
    }

    private static void DrawRecipeOutcome(ImportedRecipeRow row)
    {
        if (row.SameName == null)
        {
            ImGui.TextColored(Success, "New");
        }
        else
        {
            ImGui.TextColored(Warning, "You already have a recipe with this name.");
            if (ImGui.RadioButton("Keep yours only", row.Choice == RecipeChoice.Skip))
            {
                row.Choice = RecipeChoice.Skip;
            }

            ImGui.SameLine();
            if (ImGui.RadioButton("Keep both", row.Choice == RecipeChoice.KeepBoth))
            {
                row.Choice = RecipeChoice.KeepBoth;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"Adds it as \"{row.Source.Recipe.Name}{ImportPlan.ImportedSuffix}\".");
            }
        }

        if (row.MissingIngredients > 0)
        {
            ImGui.TextColored(Failure, row.MissingIngredients == 1
                ? "1 of its ingredients isn't in this code or your pantry."
                : $"{row.MissingIngredients} of its ingredients aren't in this code or your pantry.");
        }
    }

    private void ReadClipboard()
    {
        ClearPlan();
        messageFailed = true;
        var text = ImGui.GetClipboardText();
        if (string.IsNullOrWhiteSpace(text))
        {
            message = "The clipboard is empty.";
            return;
        }

        ExportPackage? package;
        try
        {
            package = DataEncoder.Decode<ExportPackage>(text);
        }
        catch (Exception exception)
        {
            log.Debug(exception, "The clipboard does not hold an export code.");
            message = "The clipboard doesn't hold a Bartender Sim export code.";
            return;
        }

        if (package == null)
        {
            message = "The clipboard doesn't hold a Bartender Sim export code.";
            return;
        }

        if (package.Version > ExportPackage.CurrentVersion)
        {
            message = "This code comes from a newer Bartender Sim. Update the plugin to import it.";
            return;
        }

        plan = ImportPlan.Create(package, book, recipes);
        foreach (var row in plan.Ingredients)
        {
            row.Texture = LoadPicture(row.Source.Picture, row.Source.Entry.Name);
        }

        foreach (var row in plan.Recipes)
        {
            row.Texture = LoadPicture(row.Source.Picture, row.Source.Recipe.Name);
        }

        message = string.Empty;
        messageFailed = false;
    }

    private Task<IDalamudTextureWrap>? LoadPicture(byte[]? picture, string name)
    {
        return picture == null ? null : textureProvider.CreateFromImageAsync(picture, $"Bartender Sim import: {name}");
    }

    private void Apply(ImportPlan current)
    {
        try
        {
            var result = current.Apply(book, recipes);
            message = $"Added {result.AddedIngredients} ingredients and {result.AddedRecipes} recipes. {result.Linked} ingredients matched ones you already had.";
            if (result.SkippedRecipes > 0)
            {
                message += $" Skipped {result.SkippedRecipes} recipes you already had.";
            }

            messageFailed = false;
        }
        catch (Exception exception)
        {
            log.Error(exception, "Could not import ingredients and recipes.");
            message = "The import failed partway. See /xllog for details.";
            messageFailed = true;
        }

        ClearPlan();
    }

    private void ClearPlan()
    {
        if (plan == null)
        {
            return;
        }

        foreach (var row in plan.Ingredients)
        {
            DisposeTexture(row.Texture);
        }

        foreach (var row in plan.Recipes)
        {
            DisposeTexture(row.Texture);
        }

        plan = null;
    }

    private static void DisposeTexture(Task<IDalamudTextureWrap>? texture)
    {
        if (texture == null)
        {
            return;
        }

        if (texture.IsCompletedSuccessfully)
        {
            texture.Result.Dispose();
            return;
        }

        _ = texture.ContinueWith(
            finished =>
            {
                if (finished.IsCompletedSuccessfully)
                {
                    finished.Result.Dispose();
                }
            },
            TaskScheduler.Default);
    }
}
