namespace BartenderSim;

[Serializable]
public sealed class RecipeIngredient
{
    public uint IconId { get; set; }

    public int Count { get; set; } = 1;
}
