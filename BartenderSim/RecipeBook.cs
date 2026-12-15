using Dalamud.Interface.Textures;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class RecipeBook
{
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly Configuration configuration;
    private readonly IngredientBook ingredients;
    private readonly ITextureProvider textureProvider;

    public RecipeBook(IDalamudPluginInterface pluginInterface, Configuration configuration, IngredientBook ingredients, ITextureProvider textureProvider)
    {
        this.textureProvider = textureProvider;
        PictureDirectory = Path.Combine(pluginInterface.GetPluginConfigDirectory(), "recipes");
        this.pluginInterface = pluginInterface;
        this.configuration = configuration;
        this.ingredients = ingredients;
    }

    public int Revision { get; private set; }

    public string PictureDirectory { get; }

    public List<RecipeEntry> Recipes => configuration.Recipes ??= Seed();

    public ISharedImmediateTexture? Picture(RecipeEntry recipe)
    {
        return recipe.Picture == null ? null : textureProvider.GetFromFileAbsolute(Path.Combine(PictureDirectory, recipe.Picture));
    }

    public string NewPicturePath()
    {
        Directory.CreateDirectory(PictureDirectory);
        return Path.Combine(PictureDirectory, $"recipe-{DateTime.UtcNow.Ticks}.png");
    }

    public void SetPicture(RecipeEntry recipe, string path)
    {
        DeletePictureFile(recipe);
        recipe.Picture = Path.GetFileName(path);
        Save();
    }

    public void RemovePicture(RecipeEntry recipe)
    {
        DeletePictureFile(recipe);
        recipe.Picture = null;
        Save();
    }

    public RecipeEntry Add()
    {
        var recipe = new RecipeEntry { Name = $"New recipe {Recipes.Count + 1}" };
        Recipes.Add(recipe);
        Save();
        return recipe;
    }

    public RecipeEntry Duplicate(RecipeEntry source)
    {
        var copy = new RecipeEntry
        {
            Name = $"{source.Name} (copy)",
            Method = source.Method,
            OnIce = source.OnIce,
            Garnish = source.Garnish,
            Glass = source.Glass,
            Price = source.Price,
            Notes = source.Notes,
        };

        foreach (var ingredient in source.Ingredients)
        {
            copy.Ingredients.Add(new RecipeIngredient { IconId = ingredient.IconId, Count = ingredient.Count });
        }

        if (source.Picture != null)
        {
            var sourcePath = Path.Combine(PictureDirectory, source.Picture);
            if (File.Exists(sourcePath))
            {
                var copyPath = NewPicturePath();
                File.Copy(sourcePath, copyPath);
                copy.Picture = Path.GetFileName(copyPath);
            }
        }

        Recipes.Insert(Recipes.IndexOf(source) + 1, copy);
        Save();
        return copy;
    }

    public void Delete(RecipeEntry recipe)
    {
        DeletePictureFile(recipe);
        Recipes.Remove(recipe);
        Save();
    }

    public void Move(RecipeEntry recipe, int offset)
    {
        var index = Recipes.IndexOf(recipe);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= Recipes.Count)
        {
            return;
        }

        Recipes.RemoveAt(index);
        Recipes.Insert(target, recipe);
        Save();
    }

    public void Save()
    {
        pluginInterface.SavePluginConfig(configuration);
        Revision++;
    }

    private void DeletePictureFile(RecipeEntry recipe)
    {
        if (recipe.Picture == null)
        {
            return;
        }

        var path = Path.Combine(PictureDirectory, recipe.Picture);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private List<RecipeEntry> Seed()
    {
        var recipes = new List<RecipeEntry>
        {
            Starter("Sunset Static", [2, 3, 0, 0, 1], MixMethod.Build, true, Garnish.LemonTwist, GlassKind.Tumbler, 140, "Sweet and fizzy, with a light kick."),
            Starter("Moss Garden", [0, 3, 2, 1, 0], MixMethod.Shake, true, Garnish.Mint, GlassKind.TallGlass, 120, "Bitter and refreshing."),
            Starter("Velvet Thunder", [1, 0, 0, 2, 3], MixMethod.Shake, false, Garnish.Cherry, GlassKind.CocktailCup, 210, "Creamy on top, strong underneath."),
            Starter("Blue Hour", [0, 4, 0, 0, 2], MixMethod.Stir, false, Garnish.LemonTwist, GlassKind.CocktailCup, 180, "Cold, clear and sharp."),
            Starter("Hearthlight", [4, 0, 0, 2, 0], MixMethod.Stir, true, Garnish.None, GlassKind.Tumbler, 160, "Sweet and warm."),
            Starter("Neon Drizzle", [1, 1, 1, 1, 1], MixMethod.Shake, true, Garnish.Cherry, GlassKind.TallGlass, 150, "A little of everything."),
            Starter("Quiet Harbor", [0, 3, 0, 2, 0], MixMethod.Build, true, Garnish.Mint, GlassKind.TallGlass, 90, "Soft and mild."),
        };

        configuration.Recipes = recipes;
        pluginInterface.SavePluginConfig(configuration);
        return recipes;
    }

    private RecipeEntry Starter(string name, int[] familyPortions, MixMethod method, bool onIce, Garnish garnish, GlassKind glass, int price, string notes)
    {
        var recipe = new RecipeEntry
        {
            Name = name,
            Method = method,
            OnIce = onIce,
            Garnish = garnish,
            Glass = glass,
            Price = price,
            Notes = notes,
        };

        for (var family = 0; family < familyPortions.Length; family++)
        {
            if (familyPortions[family] == 0)
            {
                continue;
            }

            var pick = FirstOfFamily(family);
            if (pick != null)
            {
                recipe.Ingredients.Add(new RecipeIngredient { IconId = pick.IconId, Count = familyPortions[family] });
            }
        }

        return recipe;
    }

    private IngredientRecord? FirstOfFamily(int family)
    {
        foreach (var record in ingredients.Records)
        {
            if (record.Family == family)
            {
                return record;
            }
        }

        return null;
    }
}
