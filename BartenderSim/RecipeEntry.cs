namespace BartenderSim;

[Serializable]
public sealed class RecipeEntry
{
    public const int GarnishSlots = 3;

    public string Name { get; set; } = string.Empty;

    public List<RecipeIngredient> Ingredients { get; set; } = new();

    public MixMethod Method { get; set; } = MixMethod.Build;

    public bool OnIce { get; set; }

    public bool Rim { get; set; }

    public bool Strain { get; set; }

    public uint GarnishIngredient { get; set; }

    public uint SecondGarnishIngredient { get; set; }

    public uint ThirdGarnishIngredient { get; set; }

    public GlassKind Glass { get; set; } = GlassKind.Tumbler;

    public int Price { get; set; } = 100;

    public string Notes { get; set; } = string.Empty;

    public string? Picture { get; set; }

    public uint GarnishAt(int slot)
    {
        return slot switch
        {
            0 => GarnishIngredient,
            1 => SecondGarnishIngredient,
            _ => ThirdGarnishIngredient,
        };
    }

    public void SetGarnishAt(int slot, uint iconId)
    {
        switch (slot)
        {
            case 0:
                GarnishIngredient = iconId;
                break;
            case 1:
                SecondGarnishIngredient = iconId;
                break;
            default:
                ThirdGarnishIngredient = iconId;
                break;
        }
    }

    public uint[] Garnishes()
    {
        return [GarnishIngredient, SecondGarnishIngredient, ThirdGarnishIngredient];
    }

    public bool HasAnyGarnish()
    {
        return GarnishIngredient != 0 || SecondGarnishIngredient != 0 || ThirdGarnishIngredient != 0;
    }

    public bool UsesGarnish(uint iconId)
    {
        return iconId != 0 && (GarnishIngredient == iconId || SecondGarnishIngredient == iconId || ThirdGarnishIngredient == iconId);
    }

    public bool HasSameGarnishes(RecipeEntry other)
    {
        return GarnishMatch.SameSet(Garnishes(), other.Garnishes());
    }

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
