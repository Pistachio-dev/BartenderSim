using Dalamud.Interface.Textures.TextureWraps;

namespace BartenderSim;

public enum IngredientChoice
{
    UseExisting,
    KeepBoth,
}

public enum RecipeChoice
{
    Skip,
    KeepBoth,
}

public sealed class ImportedIngredientRow
{
    public ImportedIngredientRow(ExportedIngredient source)
    {
        Source = source;
    }

    public ExportedIngredient Source { get; }

    public IngredientRecord? SameIcon { get; init; }

    public IngredientRecord? SameName { get; init; }

    public bool Unavailable { get; init; }

    public IngredientChoice Choice { get; set; } = IngredientChoice.UseExisting;

    public Task<IDalamudTextureWrap>? Texture { get; set; }
}

public sealed class ImportedRecipeRow
{
    public ImportedRecipeRow(ExportedRecipe source)
    {
        Source = source;
    }

    public ExportedRecipe Source { get; }

    public RecipeEntry? SameName { get; init; }

    public int MissingIngredients { get; init; }

    public RecipeChoice Choice { get; set; } = RecipeChoice.Skip;

    public Task<IDalamudTextureWrap>? Texture { get; set; }
}

public sealed class ImportPlan
{
    public const string ImportedSuffix = " (imported)";

    private ImportPlan()
    {
    }

    public List<ImportedIngredientRow> Ingredients { get; } = new();

    public List<ImportedRecipeRow> Recipes { get; } = new();

    public static ImportPlan Create(ExportPackage package, IngredientBook book, RecipeBook recipes)
    {
        var plan = new ImportPlan();
        var available = new HashSet<uint>();
        foreach (var ingredient in package.Ingredients)
        {
            var isCustom = IngredientBook.IsCustomId(ingredient.IconId);
            var sameIcon = isCustom ? null : book.Find(ingredient.IconId);
            var unavailable = isCustom && ingredient.Picture == null;
            if (!unavailable)
            {
                available.Add(ingredient.IconId);
            }

            plan.Ingredients.Add(new ImportedIngredientRow(ingredient)
            {
                SameIcon = sameIcon,
                SameName = sameIcon == null ? book.FindByName(ingredient.Entry.Name) : null,
                Unavailable = unavailable,
            });
        }

        foreach (var exported in package.Recipes)
        {
            var recipe = exported.Recipe;
            var missing = 0;
            foreach (var part in recipe.Ingredients)
            {
                if (!IsResolvable(part.IconId, available, book))
                {
                    missing++;
                }
            }

            for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
            {
                var garnish = recipe.GarnishAt(slot);
                if (garnish != 0 && !IsResolvable(garnish, available, book))
                {
                    missing++;
                }
            }

            plan.Recipes.Add(new ImportedRecipeRow(exported)
            {
                SameName = recipes.FindByName(recipe.Name),
                MissingIngredients = missing,
            });
        }

        return plan;
    }

    public ImportResult Apply(IngredientBook book, RecipeBook recipes)
    {
        var result = new ImportResult();
        var idMap = new Dictionary<uint, uint>();
        foreach (var row in Ingredients)
        {
            var sourceId = row.Source.IconId;
            if (row.Unavailable)
            {
                continue;
            }

            if (row.SameIcon != null)
            {
                idMap[sourceId] = row.SameIcon.IconId;
                result.Linked++;
                continue;
            }

            if (row.SameName != null && row.Choice == IngredientChoice.UseExisting)
            {
                idMap[sourceId] = row.SameName.IconId;
                result.Linked++;
                continue;
            }

            var entry = row.Source.Entry;
            if (row.SameName != null)
            {
                entry.Name += ImportedSuffix;
            }

            idMap[sourceId] = book.Import(sourceId, entry, row.Source.Picture);
            result.AddedIngredients++;
        }

        foreach (var row in Recipes)
        {
            if (row.SameName != null && row.Choice == RecipeChoice.Skip)
            {
                result.SkippedRecipes++;
                continue;
            }

            var recipe = row.Source.Recipe;
            if (row.SameName != null)
            {
                recipe.Name += ImportedSuffix;
            }

            recipe.Ingredients = Remap(recipe.Ingredients, idMap);
            for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
            {
                var garnish = recipe.GarnishAt(slot);
                recipe.SetGarnishAt(slot, garnish == 0 ? 0 : MapId(garnish, idMap));
            }
            recipes.Import(recipe, row.Source.Picture);
            result.AddedRecipes++;
        }

        return result;
    }

    private static bool IsResolvable(uint iconId, HashSet<uint> available, IngredientBook book)
    {
        return available.Contains(iconId) || (!IngredientBook.IsCustomId(iconId) && book.Find(iconId) != null);
    }

    private static uint MapId(uint iconId, Dictionary<uint, uint> idMap)
    {
        if (idMap.TryGetValue(iconId, out var mapped))
        {
            return mapped;
        }

        return IngredientBook.IsCustomId(iconId) ? 0 : iconId;
    }

    private static List<RecipeIngredient> Remap(List<RecipeIngredient> parts, Dictionary<uint, uint> idMap)
    {
        var remapped = new List<RecipeIngredient>();
        foreach (var part in parts)
        {
            var target = MapId(part.IconId, idMap);
            if (target == 0)
            {
                continue;
            }

            var merged = false;
            foreach (var existing in remapped)
            {
                if (existing.IconId == target)
                {
                    existing.Count += part.Count;
                    merged = true;
                    break;
                }
            }

            if (!merged)
            {
                remapped.Add(new RecipeIngredient { IconId = target, Count = part.Count });
            }
        }

        return remapped;
    }
}

public sealed class ImportResult
{
    public int AddedIngredients { get; set; }

    public int Linked { get; set; }

    public int AddedRecipes { get; set; }

    public int SkippedRecipes { get; set; }
}
