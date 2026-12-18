namespace BartenderSim;

public sealed class ExportPackage
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<ExportedIngredient> Ingredients { get; set; } = new();

    public List<ExportedRecipe> Recipes { get; set; } = new();
}

public sealed class ExportedIngredient
{
    public uint IconId { get; set; }

    public IngredientEntry Entry { get; set; } = new();

    public byte[]? Picture { get; set; }
}

public sealed class ExportedRecipe
{
    public RecipeEntry Recipe { get; set; } = new();

    public byte[]? Picture { get; set; }
}
