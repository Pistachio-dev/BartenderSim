using Dalamud.Configuration;

namespace BartenderSim;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public Dictionary<uint, IngredientEntry> Ingredients { get; set; } = new();

    public List<RecipeEntry>? Recipes { get; set; }

    public List<uint> RemovedIngredients { get; set; } = new();

    public float SoundVolume { get; set; } = 0.6f;

    public ChatChannel ChatChannel { get; set; } = ChatChannel.JustMe;

    public bool PlayEmotes { get; set; } = true;
}
