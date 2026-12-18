using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Dalamud.Utility;

namespace BartenderSim;

public sealed class BarWindow : Window
{
    private const float StationWidth = 360f;
    private const float PreviewWidth = 220f;
    private const float TabletWidth = 380f;
    private const string KofiLabel = "Support me on Ko-fi";
    private const string KofiUrl = "https://ko-fi.com/pistachiodev";

    private readonly Action toggleIngredients;
    private readonly Action toggleRecipes;
    private readonly Action toggleSettings;
    private readonly Action toggleExport;
    private readonly Action openImport;
    private readonly PantryPanel pantry;
    private readonly PreparationPanel preparation;
    private readonly GlassPanel glass;
    private readonly RecipeTablet tablet;

    public BarWindow(ITextureProvider textureProvider, IngredientBook book, RecipeBook recipes, string spriteDirectory, Action<DrinkVerdict> serve, Action<BarEmote> emote, Action toggleIngredients, Action toggleRecipes, Action toggleSettings, Action toggleExport, Action openImport, SoundPlayer sounds)
        : base("Bartender Sim###BartenderSimBar")
    {
        this.toggleIngredients = toggleIngredients;
        this.toggleRecipes = toggleRecipes;
        this.toggleSettings = toggleSettings;
        this.toggleExport = toggleExport;
        this.openImport = openImport;

        var session = new BarSession(book, recipes, sounds, serve, emote);
        var glassArt = new GlassArt(textureProvider, spriteDirectory);
        pantry = new PantryPanel(book, session);
        preparation = new PreparationPanel(book, glassArt, session);
        glass = new GlassPanel(book, recipes, glassArt, session);
        tablet = new RecipeTablet(book, recipes);

        Size = new Vector2(1000, 650);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(880, 590),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void PreDraw()
    {
        NeonTheme.Push();
    }

    public override void PostDraw()
    {
        NeonTheme.Pop();
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        DrawToolbar();

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var stationWidth = MathF.Max(StationWidth * scale, ImGui.GetContentRegionAvail().X - ((PreviewWidth + TabletWidth) * scale) - (spacing * 2f));
        if (ImGui.BeginChild("##station", new Vector2(stationWidth, 0), true))
        {
            DrawStation(scale);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##preview", new Vector2(PreviewWidth * scale, 0), true))
        {
            glass.Draw(scale);
        }

        ImGui.EndChild();
        ImGui.SameLine();

        if (ImGui.BeginChild("##tablet", Vector2.Zero, true))
        {
            tablet.Draw(scale);
        }

        ImGui.EndChild();
        pantry.DrawDraggedIcon(scale);
    }

    private void DrawToolbar()
    {
        if (ImGui.Button("Ingredients"))
        {
            toggleIngredients();
        }

        ImGui.SameLine();
        if (ImGui.Button("Recipes"))
        {
            toggleRecipes();
        }

        ImGui.SameLine();
        if (ImGui.Button("Settings"))
        {
            toggleSettings();
        }

        ImGui.SameLine();
        if (ImGui.Button("Export"))
        {
            toggleExport();
        }

        ImGui.SameLine();
        if (ImGui.Button("Import"))
        {
            openImport();
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Import ingredients and recipes from a code in the clipboard.");
        }

        DrawKofiButton();
    }

    private static void DrawKofiButton()
    {
        var width = ImGui.CalcTextSize(KofiLabel).X + (ImGui.GetStyle().FramePadding.X * 2f);
        ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX(), ImGui.GetWindowContentRegionMax().X - width));
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(1f, 0.37f, 0.36f, 0.85f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 0.47f, 0.46f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.9f, 0.3f, 0.3f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 1f));
        if (ImGui.Button(KofiLabel))
        {
            Util.OpenLink(KofiUrl);
        }

        ImGui.PopStyleColor(4);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(KofiUrl);
        }
    }

    private void DrawStation(float scale)
    {
        var style = ImGui.GetStyle();
        var preparationHeight = PreparationPanel.Height(scale);
        var fixedHeight = PantryPanel.FixedHeight(scale);

        var gap = style.ItemSpacing.X * 0.5f;
        var gridWidth = ImGui.GetContentRegionAvail().X - (style.WindowPadding.X * 2f);
        var columns = Math.Max(1, (int)((gridWidth + gap) / ((PantryPanel.CellSize * scale) + gap)));
        var cell = ((gridWidth + gap) / columns) - gap;
        var room = ImGui.GetContentRegionAvail().Y - preparationHeight - style.ItemSpacing.Y - fixedHeight;
        var rows = Math.Max(2, (int)((room + gap) / (cell + gap)));
        var pantryHeight = fixedHeight + (rows * (cell + gap));
        const ImGuiWindowFlags PantryFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        if (ImGui.BeginChild("##pantry", new Vector2(0, pantryHeight), true, PantryFlags))
        {
            pantry.Draw(columns, rows, cell, gap, scale);
        }

        ImGui.EndChild();

        if (ImGui.BeginChild("##preparation", Vector2.Zero, true))
        {
            preparation.Draw(scale);
        }

        ImGui.EndChild();
    }
}
