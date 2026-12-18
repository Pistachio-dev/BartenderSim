using Dalamud.Interface.Textures;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class RecipeBook
{
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly Configuration configuration;
    private readonly ITextureProvider textureProvider;

    public RecipeBook(IDalamudPluginInterface pluginInterface, Configuration configuration, ITextureProvider textureProvider)
    {
        this.textureProvider = textureProvider;
        PictureDirectory = Path.Combine(pluginInterface.GetPluginConfigDirectory(), "recipes");
        this.pluginInterface = pluginInterface;
        this.configuration = configuration;
    }

    public int Revision { get; private set; }

    public string PictureDirectory { get; }

    public List<RecipeEntry> Recipes => configuration.Recipes ??= new();

    public ISharedImmediateTexture? Picture(RecipeEntry recipe)
    {
        return recipe.Picture == null ? null : textureProvider.GetFromFileAbsolute(Path.Combine(PictureDirectory, recipe.Picture));
    }

    public string NewPicturePath()
    {
        Directory.CreateDirectory(PictureDirectory);
        var ticks = DateTime.UtcNow.Ticks;
        var path = Path.Combine(PictureDirectory, $"recipe-{ticks}.png");
        while (File.Exists(path))
        {
            ticks++;
            path = Path.Combine(PictureDirectory, $"recipe-{ticks}.png");
        }

        return path;
    }

    public RecipeEntry? FindByName(string name)
    {
        foreach (var recipe in Recipes)
        {
            if (string.Equals(recipe.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return recipe;
            }
        }

        return null;
    }

    public void Import(RecipeEntry recipe, byte[]? picture)
    {
        recipe.Picture = null;
        if (picture != null)
        {
            var path = NewPicturePath();
            File.WriteAllBytes(path, picture);
            recipe.Picture = Path.GetFileName(path);
        }

        Recipes.Add(recipe);
        Save();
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
            Rim = source.Rim,
            Strain = source.Strain,
            GarnishIngredient = source.GarnishIngredient,
            SecondGarnishIngredient = source.SecondGarnishIngredient,
            ThirdGarnishIngredient = source.ThirdGarnishIngredient,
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
}
