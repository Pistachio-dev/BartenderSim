namespace BartenderSim;

public sealed class IngredientRecord
{
    public IngredientRecord(uint iconId, uint headerIconId, string category, IngredientEntry entry)
    {
        IconId = iconId;
        HeaderIconId = headerIconId;
        Category = category;
        Entry = entry;
        TagText = string.Join(", ", entry.Tags);
    }

    public uint IconId { get; }

    public uint HeaderIconId { get; }

    public string Category { get; }

    public IngredientEntry Entry { get; }

    public string TagText { get; set; }

    public int Family { get; set; } = BarMenu.NoFamily;

    public string? ImagePath { get; init; }

    public bool IsCustom => HeaderIconId == 0;

    public bool HasOwnPicture => ImagePath != null;
}
