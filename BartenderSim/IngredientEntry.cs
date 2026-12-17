namespace BartenderSim;

[Serializable]
public sealed class IngredientEntry
{
    public string Name { get; set; } = string.Empty;

    public List<string> Tags { get; set; } = new();

    public string? CustomImage { get; set; }

    public IngredientType Type { get; set; } = IngredientType.Default;
}
