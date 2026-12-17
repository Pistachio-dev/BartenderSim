using System.Numerics;

namespace BartenderSim;

public enum MixMethod
{
    Build,
    Stir,
    Shake,
}

public enum Garnish
{
    None,
    LemonTwist,
    Mint,
    Cherry,
}

public enum GlassKind
{
    Tumbler,
    TallGlass,
    CocktailCup,
}

public sealed class Ingredient
{
    public Ingredient(string name, string flavor, Vector4 color)
    {
        Name = name;
        Flavor = flavor;
        Color = color;
    }

    public string Name { get; }

    public string Flavor { get; }

    public Vector4 Color { get; }
}

public static class BarMenu
{
    public const int MaximumPortions = 12;

    public const int NoFamily = -1;

    public static readonly Ingredient[] Ingredients =
    [
        new("Sweet", "fruit", new Vector4(1f, 0.45f, 0.15f, 1f)),
        new("Fresh", "spices and herbs", new Vector4(0.3f, 0.85f, 1f, 1f)),
        new("Bitter", "vegetables and mushrooms", new Vector4(0.35f, 0.8f, 0.3f, 1f)),
        new("Creamy", "dairy, eggs, oil and grains", new Vector4(1f, 0.92f, 0.78f, 1f)),
        new("Strong", "seasonings and meat", new Vector4(0.7f, 0.35f, 1f, 1f)),
    ];

    public static int FamilyOf(uint categoryHeaderId)
    {
        return categoryHeaderId switch
        {
            25300 => 0,
            24475 => 1,
            25200 or 25400 => 2,
            25050 or 25250 or 25350 or 25450 => 3,
            25100 or 25150 => 4,
            _ => NoFamily,
        };
    }

    public static readonly Vector4 OtherColor = new(0.72f, 0.72f, 0.76f, 1f);

    public static string FamilyName(int family)
    {
        return family == NoFamily ? "Other" : Ingredients[family].Name;
    }

    public static Vector4 FamilyColor(int family)
    {
        return family == NoFamily ? OtherColor : Ingredients[family].Color;
    }

    public static string Label(IngredientType type)
    {
        return type switch
        {
            IngredientType.Bottled => "Bottled",
            IngredientType.Chopped => "Chopped",
            _ => "Default",
        };
    }

    public static string Label(MixMethod method)
    {
        return method switch
        {
            MixMethod.Build => "Build",
            MixMethod.Stir => "Stir",
            _ => "Shake",
        };
    }

    public static string Label(Garnish garnish)
    {
        return garnish switch
        {
            Garnish.None => "No garnish",
            Garnish.LemonTwist => "Lemon twist",
            Garnish.Mint => "Mint sprig",
            _ => "Cherry",
        };
    }

    public static string Label(GlassKind glass)
    {
        return glass switch
        {
            GlassKind.Tumbler => "Tumbler",
            GlassKind.TallGlass => "Tall glass",
            _ => "Cocktail cup",
        };
    }

    public static string FileName(GlassKind glass)
    {
        return glass switch
        {
            GlassKind.Tumbler => "tumbler",
            GlassKind.TallGlass => "tall_glass",
            _ => "cocktail_cup",
        };
    }
}
