using Dalamud.Plugin;

namespace BartenderSim;

public static class DefaultData
{
    private const string FolderName = "Defaults";
    private const string ConfigName = "config.json";
    private static readonly string[] PictureFolders = ["ingredients", "recipes"];

    public static void InstallIfMissing(IDalamudPluginInterface pluginInterface)
    {
        if (pluginInterface.ConfigFile.Exists)
        {
            return;
        }

        var source = Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, FolderName);
        var configSource = Path.Combine(source, ConfigName);
        if (!File.Exists(configSource))
        {
            return;
        }

        var configDirectory = pluginInterface.GetPluginConfigDirectory();
        foreach (var folder in PictureFolders)
        {
            CopyPictures(Path.Combine(source, folder), Path.Combine(configDirectory, folder));
        }

        File.Copy(configSource, pluginInterface.ConfigFile.FullName);
    }

    private static void CopyPictures(string from, string to)
    {
        if (!Directory.Exists(from))
        {
            return;
        }

        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from, "*.png"))
        {
            var target = Path.Combine(to, Path.GetFileName(file));
            if (!File.Exists(target))
            {
                File.Copy(file, target);
            }
        }
    }
}
