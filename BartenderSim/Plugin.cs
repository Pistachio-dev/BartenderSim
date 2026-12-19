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
    private readonly SettingsWindow settings;
    private readonly ExportWindow export;
    private readonly ImportWindow import;
    private readonly IPlayerState playerState;
    private readonly SoundPlayer sounds;
    private readonly ChatSender chatSender;
    private readonly Configuration configuration;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        ITextureProvider textureProvider,
        ITextureReadbackProvider textureReadback,
        IChatGui chatGui,
        IClientState clientState,
        IFramework framework,
        IPlayerState playerState,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.playerState = playerState;

        var spriteDirectory = Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Sprites");
        DefaultData.InstallIfMissing(pluginInterface);
        configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        chatSender = new ChatSender(framework, chatGui, clientState, log);
        sounds = new SoundPlayer(Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Sounds"), configuration.SoundVolume, log);
        var book = new IngredientBook(pluginInterface, configuration, textureProvider);
        var recipeBook = new RecipeBook(pluginInterface, configuration, textureProvider);
        pictureEditor = new PictureEditorWindow(textureProvider, textureReadback, book, recipeBook, Path.Combine(spriteDirectory, "icon_background.png"));
        windowSystem.AddWindow(pictureEditor);
        ingredients = new IngredientsWindow(textureProvider, book, recipeBook, pictureEditor);
        windowSystem.AddWindow(ingredients);
        recipesWindow = new RecipesWindow(book, recipeBook, pictureEditor);
        windowSystem.AddWindow(recipesWindow);
        settings = new SettingsWindow(pluginInterface, configuration, sounds);
        windowSystem.AddWindow(settings);
        export = new ExportWindow(book, recipeBook, log);
        windowSystem.AddWindow(export);
        import = new ImportWindow(textureProvider, book, recipeBook, log);
        windowSystem.AddWindow(import);
        bar = new BarWindow(textureProvider, book, recipeBook, spriteDirectory, ServeDrink, PlayEmote, ingredients.Toggle, recipesWindow.Toggle, settings.Toggle, export.Toggle, import.OpenFromClipboard, sounds);
        windowSystem.AddWindow(bar);

        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open or close Bartender Sim.",
        });

        pluginInterface.UiBuilder.Draw += windowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi += bar.Toggle;
        pluginInterface.UiBuilder.OpenConfigUi += settings.Toggle;
    }

    public void Dispose()
    {
        pluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi -= bar.Toggle;
        pluginInterface.UiBuilder.OpenConfigUi -= settings.Toggle;
        pictureEditor.Dispose();
        import.Dispose();
        sounds.Dispose();
        chatSender.Dispose();
        windowSystem.RemoveAllWindows();
        commandManager.RemoveHandler(CommandName);
    }

    private void ServeDrink(DrinkVerdict verdict)
    {
        chatSender.Send(BartenderName(), DrinkJudge.ChatAction(verdict), configuration.ChatChannel);
    }

    private void PlayEmote(BarEmote emote)
    {
        if (configuration.PlayEmotes)
        {
            chatSender.SendCommand(BarEmotes.Command(emote));
        }
    }

    private string BartenderName()
    {
        var fullName = playerState.IsLoaded ? playerState.CharacterName : string.Empty;
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return "The bartender";
        }

        var space = fullName.IndexOf(' ');
        return space > 0 ? fullName[..space] : fullName;
    }

    private void OnCommand(string command, string arguments)
    {
        bar.Toggle();
    }
}
