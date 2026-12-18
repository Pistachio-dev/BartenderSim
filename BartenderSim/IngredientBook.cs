using Dalamud.Interface.Textures;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class IngredientBook
{
    public const string CustomCategory = "Custom";
    private const string IngredientPrefix = "Ingredient: ";
    private const uint FirstCustomId = 1_000_000;

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ITextureProvider textureProvider;
    private readonly Configuration configuration;
    private IngredientRecord[]? records;

    public IngredientBook(IDalamudPluginInterface pluginInterface, Configuration configuration, ITextureProvider textureProvider)
    {
        this.pluginInterface = pluginInterface;
        this.textureProvider = textureProvider;
        this.configuration = configuration;
        ImageDirectory = Path.Combine(pluginInterface.GetPluginConfigDirectory(), "ingredients");
    }

    public string ImageDirectory { get; }

    public IngredientRecord? Find(uint iconId)
    {
        foreach (var record in Records)
        {
            if (record.IconId == iconId)
            {
                return record;
            }
        }

        return null;
    }

    public static bool IsCustomId(uint iconId)
    {
        return iconId >= FirstCustomId;
    }

    public IngredientRecord? FindByName(string name)
    {
        foreach (var record in Records)
        {
            if (string.Equals(record.Entry.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return record;
            }
        }

        return null;
    }

    public uint Import(uint iconId, IngredientEntry entry, byte[]? picture)
    {
        var targetId = IsCustomId(iconId) ? NextCustomId() : iconId;
        entry.CustomImage = null;
        if (picture != null)
        {
            var path = NewImagePath(targetId);
            File.WriteAllBytes(path, picture);
            entry.CustomImage = Path.GetFileName(path);
        }

        configuration.RemovedIngredients.Remove(targetId);
        configuration.Ingredients[targetId] = entry;
        Reload();
        return targetId;
    }

    public ISharedImmediateTexture Texture(IngredientRecord record)
    {
        return record.ImagePath != null
            ? textureProvider.GetFromFileAbsolute(record.ImagePath)
            : textureProvider.GetFromGameIcon(new GameIconLookup(record.IconId));
    }

    public string NewImagePath(uint iconId)
    {
        Directory.CreateDirectory(ImageDirectory);
        return Path.Combine(ImageDirectory, $"ingredient-{iconId}-{DateTime.UtcNow.Ticks}.png");
    }

    public uint NextCustomId()
    {
        var next = FirstCustomId;
        foreach (var iconId in configuration.Ingredients.Keys)
        {
            if (iconId >= next)
            {
                next = iconId + 1;
            }
        }

        return next;
    }

    public void AddCustom(uint iconId, string name, string tagText, IngredientType type, string imagePath)
    {
        var trimmed = name.Trim();
        configuration.Ingredients[iconId] = new IngredientEntry
        {
            Name = trimmed.Length > 0 ? trimmed : $"{CustomCategory} {iconId - FirstCustomId + 1}",
            Tags = ParseTags(tagText),
            CustomImage = Path.GetFileName(imagePath),
            Type = type,
        };
        Reload();
    }

    public void ReplaceImage(IngredientRecord record, string imagePath)
    {
        var previous = record.ImagePath;
        record.Entry.CustomImage = Path.GetFileName(imagePath);
        Reload();
        DeleteFile(previous);
    }

    public void Delete(IngredientRecord record)
    {
        configuration.Ingredients.Remove(record.IconId);
        if (!record.IsCustom)
        {
            configuration.RemovedIngredients.Add(record.IconId);
        }

        Reload();
        DeleteFile(record.ImagePath);
    }

    public int Revision { get; private set; }

    public IngredientRecord[] Records => records ??= Load();

    public void Update(IngredientRecord record, string name, string tagText)
    {
        var trimmed = name.Trim();
        record.Entry.Name = trimmed.Length > 0 ? trimmed : $"{record.Category} {NumberInCategory(record)}";
        record.Entry.Tags = ParseTags(tagText);
        record.TagText = string.Join(", ", record.Entry.Tags);
        record.Family = FamilyFromTags(record.Entry.Tags);
        Save();
    }

    public void SetType(IngredientRecord record, IngredientType type)
    {
        record.Entry.Type = type;
        Save();
    }

    public int NumberInCategory(IngredientRecord record)
    {
        var number = 0;
        foreach (var other in Records)
        {
            if (other.Category != record.Category)
            {
                continue;
            }

            number++;
            if (other == record)
            {
                return number;
            }
        }

        return number;
    }

    public static int FamilyFromTags(List<string> tags)
    {
        foreach (var tag in tags)
        {
            for (var family = 0; family < BarMenu.Ingredients.Length; family++)
            {
                if (string.Equals(tag, BarMenu.Ingredients[family].Name, StringComparison.OrdinalIgnoreCase))
                {
                    return family;
                }
            }
        }

        return BarMenu.NoFamily;
    }

    private IngredientRecord[] Load()
    {
        var found = new List<IngredientRecord>();
        var gameIds = new HashSet<uint>();
        var added = false;
        for (var index = 0; index < IconCategory.All.Length; index++)
        {
            var category = IconCategory.All[index];
            if (!category.Label.StartsWith(IngredientPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var label = category.Label[IngredientPrefix.Length..];
            var number = 0;
            foreach (var iconId in category.EnsureIcons(textureProvider, index))
            {
                number++;
                if (configuration.RemovedIngredients.Contains(iconId))
                {
                    continue;
                }
                if (!configuration.Ingredients.TryGetValue(iconId, out var entry))
                {
                    entry = CreateDefault(label, number, category.HeaderIconId);
                    configuration.Ingredients[iconId] = entry;
                    added = true;
                }

                gameIds.Add(iconId);
                found.Add(new IngredientRecord(iconId, category.HeaderIconId, label, entry)
                {
                    Family = FamilyFromTags(entry.Tags),
                    ImagePath = entry.CustomImage != null ? Path.Combine(ImageDirectory, entry.CustomImage) : null,
                });
            }
        }

        var customIds = new List<uint>();
        foreach (var pair in configuration.Ingredients)
        {
            if (pair.Value.CustomImage != null && !gameIds.Contains(pair.Key))
            {
                customIds.Add(pair.Key);
            }
        }

        customIds.Sort();
        foreach (var iconId in customIds)
        {
            var entry = configuration.Ingredients[iconId];
            var imagePath = Path.Combine(ImageDirectory, entry.CustomImage!);
            found.Add(new IngredientRecord(iconId, 0, CustomCategory, entry) { Family = FamilyFromTags(entry.Tags), ImagePath = imagePath });
        }

        if (added)
        {
            pluginInterface.SavePluginConfig(configuration);
        }

        return found.ToArray();
    }

    private static IngredientEntry CreateDefault(string category, int number, uint headerIconId)
    {
        var tags = new List<string> { category.ToLowerInvariant() };
        var family = BarMenu.FamilyOf(headerIconId);
        if (family != BarMenu.NoFamily)
        {
            tags.Add(BarMenu.Ingredients[family].Name.ToLowerInvariant());
        }

        return new IngredientEntry { Name = $"{category} {number}", Tags = tags };
    }

    private static List<string> ParseTags(string tagText)
    {
        var tags = new List<string>();
        foreach (var part in tagText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tag = part.ToLowerInvariant();
            if (!tags.Contains(tag))
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    private void Save()
    {
        pluginInterface.SavePluginConfig(configuration);
        Revision++;
    }

    private void Reload()
    {
        records = null;
        Save();
    }

    private static void DeleteFile(string? path)
    {
        if (path != null && File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
