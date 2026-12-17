using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/bartendersim";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly WindowSystem windowSystem = new("BartenderSim");
    private readonly BarWindow bar;
    private readonly IngredientsWindow ingredients;
    private readonly PictureEditorWindow pictureEditor;
    private readonly RecipesWindow recipesWindow;
    private readonly IChatGui chatGui;
    private readonly SoundPlayer sounds;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        ITextureProvider textureProvider,
        ITextureReadbackProvider textureReadback,
        IChatGui chatGui,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.chatGui = chatGui;

        var spriteDirectory = Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Sprites");
        DefaultData.InstallIfMissing(pluginInterface);
        sounds = new SoundPlayer(Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Sounds"), log);
        var configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        var book = new IngredientBook(pluginInterface, configuration, textureProvider);
        var recipeBook = new RecipeBook(pluginInterface, configuration, textureProvider);
        pictureEditor = new PictureEditorWindow(textureProvider, textureReadback, book, recipeBook, Path.Combine(spriteDirectory, "icon_background.png"));
        windowSystem.AddWindow(pictureEditor);
        ingredients = new IngredientsWindow(textureProvider, book, pictureEditor);
        windowSystem.AddWindow(ingredients);
        recipesWindow = new RecipesWindow(book, recipeBook, pictureEditor);
        windowSystem.AddWindow(recipesWindow);
        bar = new BarWindow(textureProvider, book, recipeBook, spriteDirectory, ServeDrink, ingredients.Toggle, recipesWindow.Toggle, sounds);
        windowSystem.AddWindow(bar);

        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open or close Neon Tap.",
        });

        pluginInterface.UiBuilder.Draw += windowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi += bar.Toggle;
    }

    public void Dispose()
    {
        pluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi -= bar.Toggle;
        pictureEditor.Dispose();
        sounds.Dispose();
        windowSystem.RemoveAllWindows();
        commandManager.RemoveHandler(CommandName);
    }

    private void ServeDrink(string drinkName)
    {
        chatGui.Print($"You served a {drinkName}.", "Bartender Sim");
    }

    private void OnCommand(string command, string arguments)
    {
        bar.Toggle();
    }
}
