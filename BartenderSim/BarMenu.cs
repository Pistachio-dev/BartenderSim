using System.Numerics;

namespace BartenderSim;

public enum MixMethod
{
    Build,
    Stir,
    Shake,
}

public enum GlassKind
{
    Tumbler,
    TallGlass,
    CocktailCup,
    WineCup,
    BeerMug,
    CoffeeCup,
}

public sealed class Ingredient
{
    public Ingredient(string name, string description, Vector4 color)
    {
        Name = name;
        Description = description;
        Color = color;
    }

    public string Name { get; }

    public string Description { get; }

    public Vector4 Color { get; }
}

public static class BarMenu
{
    public const int MaximumPortions = 14;

    public const int NoFamily = -1;

    public static readonly Ingredient[] Ingredients =
    [
        new("Liquor", "spirits and liqueurs", new Vector4(0.7f, 0.35f, 1f, 1f)),
        new("Beer", "beers, ales and ciders", new Vector4(1f, 0.82f, 0.25f, 1f)),
        new("Wine", "wines, vermouths and sparkling wines", new Vector4(1f, 0.3f, 0.42f, 1f)),
        new("Juice", "fruit and vegetable juices", new Vector4(1f, 0.55f, 0.15f, 1f)),
        new("Virgin", "sodas, syrups, creams and other alcohol-free mixers", new Vector4(0.3f, 0.85f, 1f, 1f)),
        new("Garnish", "fruit, herbs and other toppings", new Vector4(0.35f, 0.8f, 0.3f, 1f)),
    ];

    public static int FamilyOf(uint categoryHeaderId)
    {
        return categoryHeaderId switch
        {
            25300 or 24475 => 5,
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

    public static string Label(GlassKind glass)
    {
        return glass switch
        {
            GlassKind.Tumbler => "Tumbler",
            GlassKind.TallGlass => "Tall glass",
            GlassKind.WineCup => "Wine cup",
            GlassKind.BeerMug => "Beer mug",
            GlassKind.CoffeeCup => "Coffee cup",
            _ => "Cocktail cup",
        };
    }

    public static string FileName(GlassKind glass)
    {
        return glass switch
        {
            GlassKind.Tumbler => "tumbler",
            GlassKind.TallGlass => "tall_glass",
            GlassKind.WineCup => "wine_cup",
            GlassKind.BeerMug => "beer_mug",
            GlassKind.CoffeeCup => "coffee_cup",
            _ => "cocktail_cup",
        };
    }
}
