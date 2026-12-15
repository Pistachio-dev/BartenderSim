using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class IconCategory
{
    private const uint ItemRangeEnd = 20717;
    private const uint FoodRangeEnd = 25453;

    public static readonly IconCategory[] All =
    [
        new(20000, "Item: Crystal", ItemRangeEnd),
        new(20200, "Item: Materia", ItemRangeEnd),
        new(20400, "Item: Dark Matter", ItemRangeEnd),
        new(20600, "Medicine: Potion", ItemRangeEnd),
        new(20620, "Medicine: Ether", ItemRangeEnd),
        new(20640, "Medicine: Cure", ItemRangeEnd),
        new(20660, "Medicine: Miracle", ItemRangeEnd),
        new(20680, "Medicine: Poison", ItemRangeEnd),
        new(20700, "Medicine: Miracle 2", ItemRangeEnd),
        new(24000, "Cooking: Wheat"),
        new(24050, "Cooking: Goody"),
        new(24100, "Cooking: Soup"),
        new(24150, "Cooking: Vegetable"),
        new(24200, "Cooking: Fungus"),
        new(24250, "Cooking: Egg"),
        new(24300, "Cooking: Fish"),
        new(24350, "Cooking: Meat"),
        new(24400, "Cooking: Drink"),
        new(24450, "Cooking: Milk"),
        new(24475, "Ingredient: Spice"),
        new(25050, "Ingredient: Processed"),
        new(25100, "Ingredient: Seasoning"),
        new(25150, "Ingredient: Meat"),
        new(25200, "Ingredient: Vegetable"),
        new(25250, "Ingredient: Egg"),
        new(25300, "Ingredient: Fruit"),
        new(25350, "Ingredient: Wheat"),
        new(25400, "Ingredient: Fungus"),
        new(25450, "Ingredient: Oil"),
    ];

    private IconCategory(uint headerIconId, string label, uint rangeEnd = FoodRangeEnd)
    {
        HeaderIconId = headerIconId;
        RangeEnd = rangeEnd;
        Label = label;
        SelectableId = $"##category{headerIconId}";
    }

    public uint HeaderIconId { get; }

    public uint RangeEnd { get; }

    public string Label { get; }

    public string SelectableId { get; }

    public uint[]? IconIds { get; set; }

    public string Summary { get; set; } = string.Empty;

    public uint[] EnsureIcons(ITextureProvider textureProvider, int index)
    {
        if (IconIds != null)
        {
            return IconIds;
        }

        var firstId = HeaderIconId + 1;
        var lastId = LastMemberId(index);
        var found = new List<uint>();
        for (var iconId = firstId; iconId <= lastId; iconId++)
        {
            if (textureProvider.TryGetFromGameIcon(new GameIconLookup(iconId), out _))
            {
                found.Add(iconId);
            }
        }

        Summary = $"{found.Count} icons between {firstId} and {lastId}. Click one to add it as a sprite.";
        IconIds = found.ToArray();
        return IconIds;
    }

    public uint LastMemberId(int index)
    {
        return index + 1 < All.Length ? Math.Min(All[index + 1].HeaderIconId - 1, RangeEnd) : RangeEnd;
    }
}
