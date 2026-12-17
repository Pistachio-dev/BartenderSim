namespace BartenderSim;

[Serializable]
public sealed class RecipeEntry
{
    public string Name { get; set; } = string.Empty;

    public List<RecipeIngredient> Ingredients { get; set; } = new();

    public MixMethod Method { get; set; } = MixMethod.Build;

    public bool OnIce { get; set; }

    public bool Rim { get; set; }

    public bool Strain { get; set; }

    public uint GarnishIngredient { get; set; }

    public GlassKind Glass { get; set; } = GlassKind.Tumbler;

    public int Price { get; set; } = 100;

    public string Notes { get; set; } = string.Empty;

    public string? Picture { get; set; }

    public int TotalPortions()
    {
        var total = 0;
        foreach (var ingredient in Ingredients)
        {
            total += ingredient.Count;
        }

        return total;
    }

    public int CountOf(uint iconId)
    {
        foreach (var ingredient in Ingredients)
        {
            if (ingredient.IconId == iconId)
            {
                return ingredient.Count;
            }
        }

        return 0;
    }
}
