using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BartenderSim;

public sealed class GlassPanel
{
    private const float ContentIconSize = 26f;
    private const double RevealSeconds = 0.6;

    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly GlassArt glassArt;
    private readonly BarSession session;
    private readonly ResultPanel result;

    public GlassPanel(IngredientBook book, RecipeBook recipes, GlassArt glassArt, BarSession session)
    {
        this.book = book;
        this.recipes = recipes;
        this.glassArt = glassArt;
        this.session = session;
        result = new ResultPanel(session);
    }

    public void Draw(float scale)
    {
        var width = ImGui.GetContentRegionAvail().X;
        var glassSize = new Vector2(width);
        var topLeft = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        var now = ImGui.GetTime();

        if (session.PortionCount > 0)
        {
            var color = session.MixColor();
            if (session.IsMixing)
            {
                var pulse = 0.85f + (0.15f * MathF.Sin((float)now * 18f));
                color = new Vector4(color.X * pulse, color.Y * pulse, color.Z * pulse, 1f);
            }

            var liquid = glassArt.Liquid(session.Glass).GetWrapOrEmpty();
            drawList.AddImage(liquid.Handle, topLeft, topLeft + glassSize, Vector2.Zero, Vector2.One, ImGui.ColorConvertFloat4ToU32(color));
        }

        drawList.AddImage(glassArt.Glass(session.Glass).GetWrapOrEmpty().Handle, topLeft, topLeft + glassSize);
        DrawRecipeReveal(drawList, topLeft, glassSize, now, scale);
        ImGui.Dummy(glassSize);
        DrawDropTarget(drawList, topLeft, glassSize, scale);

        DrawContents(scale);
        ImGui.TextColored(NeonTheme.Muted, StatusLine());
        DrawFamilyTally(scale);
        ImGui.Spacing();

        if (session.IsMixing)
        {
            var progress = session.MixProgress(now);
            if (progress < 1f)
            {
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, NeonTheme.Neon);
                ImGui.ProgressBar(progress, new Vector2(-1, 0), session.Method == MixMethod.Shake ? "Shaking..." : "Mixing...");
                ImGui.PopStyleColor();
                return;
            }

            session.FinishMix(now);
        }

        if (session.Mixed)
        {
            result.Draw(scale);
            return;
        }

        using (NeonTheme.DisabledWhen(session.PortionCount == 0))
        {
            if (ImGui.Button("Mix", new Vector2(-1, 0)))
            {
                session.StartMix(now);
            }
        }

        if (ImGui.Button("Empty the glass", new Vector2(-1, 0)))
        {
            session.PourOut();
        }
    }

    private string StatusLine()
    {
        return $"{BarMenu.Label(session.Method)}, {(session.OnIce ? "on ice" : "neat")}{(session.Rim ? ", rimmed" : string.Empty)}{(session.Strain ? ", strained" : string.Empty)}, {GarnishText()}";
    }

    private string GarnishText()
    {
        var names = new List<string>(RecipeEntry.GarnishSlots);
        for (var slot = 0; slot < RecipeEntry.GarnishSlots; slot++)
        {
            var garnish = session.GarnishAt(slot);
            if (garnish != null)
            {
                names.Add(garnish.Entry.Name.ToLowerInvariant());
            }
        }

        return names.Count switch
        {
            0 => "no garnish",
            1 => names[0],
            _ => $"{string.Join(", ", names.GetRange(0, names.Count - 1))} and {names[^1]}",
        };
    }

    private void DrawDropTarget(ImDrawListPtr drawList, Vector2 topLeft, Vector2 glassSize, float scale)
    {
        var dropFrame = new Vector2(4f * scale);
        var hoveringGlass = session.IsDragging
            && ImGui.IsMouseHoveringRect(topLeft - dropFrame, topLeft + glassSize + dropFrame, false);
        session.HoveringGlass = hoveringGlass;
        if (!session.IsDragging)
        {
            return;
        }

        var frameColor = hoveringGlass ? NeonTheme.Cyan : NeonTheme.NeonDim;
        drawList.AddRect(topLeft - dropFrame, topLeft + glassSize + dropFrame, ImGui.ColorConvertFloat4ToU32(frameColor), 8f * scale, ImDrawFlags.None, 2f * scale);
    }

    private void DrawRecipeReveal(ImDrawListPtr drawList, Vector2 topLeft, Vector2 area, double now, float scale)
    {
        var match = session.Match;
        if (!session.Mixed || match == null)
        {
            return;
        }

        var picture = recipes.Picture(match);
        if (picture == null)
        {
            return;
        }

        var progress = Math.Clamp((float)((now - session.RevealTime) / RevealSeconds), 0f, 1f);
        var eased = 1f - ((1f - progress) * (1f - progress));
        var alpha = (uint)(eased * 255f) << 24;
        var backdrop = (uint)(eased * 200f) << 24;
        drawList.AddRectFilled(topLeft, topLeft + area, backdrop | 0x00140A1A, 10f * scale);
        var side = area.X * (0.72f + (0.08f * eased));
        var pictureTopLeft = topLeft + ((area - new Vector2(side)) * 0.5f);
        drawList.AddImage(picture.GetWrapOrEmpty().Handle, pictureTopLeft, pictureTopLeft + new Vector2(side), Vector2.Zero, Vector2.One, alpha | 0x00FFFFFF);
        drawList.AddRect(pictureTopLeft, pictureTopLeft + new Vector2(side), alpha | (ImGui.ColorConvertFloat4ToU32(NeonTheme.Cyan) & 0x00FFFFFF), 6f * scale, ImDrawFlags.None, 2f * scale);
    }

    private void DrawContents(float scale)
    {
        var count = session.PortionCount;
        if (count == 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(NeonTheme.Muted, "Drag ingredients from the pantry\nonto the glass.");
            ImGui.PopTextWrapPos();
            return;
        }

        var size = new Vector2(ContentIconSize * scale);
        var gap = 3f * scale;
        var width = ImGui.GetContentRegionAvail().X;
        var perRow = Math.Max(1, (int)((width + gap) / (size.X + gap)));
        var start = ImGui.GetCursorScreenPos();
        var removeIcon = BarSession.NoIcon;
        var drawList = ImGui.GetWindowDrawList();
        for (var index = 0; index < count; index++)
        {
            var item = session.PortionAt(index);
            var topLeft = start + new Vector2((index % perRow) * (size.X + gap), (index / perRow) * (size.Y + gap));
            ImGui.SetCursorScreenPos(topLeft);
            ImGui.PushID(index);
            ImGui.InvisibleButton("##content", size);
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"{item.Entry.Name} ({BarMenu.FamilyName(item.Family)})\nRight-click to take it out.");
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                {
                    removeIcon = item.IconId;
                }
            }

            ImGui.PopID();
            drawList.AddImage(book.Texture(item).GetWrapOrEmpty().Handle, topLeft, topLeft + size);
            drawList.AddRect(topLeft, topLeft + size, ImGui.ColorConvertFloat4ToU32(BarMenu.FamilyColor(item.Family)), 3f * scale);
        }

        var rows = (count + perRow - 1) / perRow;
        ImGui.SetCursorScreenPos(start + new Vector2(0, rows * (size.Y + gap)));
        ImGui.Dummy(Vector2.Zero);
        if (removeIcon != BarSession.NoIcon)
        {
            session.RemoveFromGlass(removeIcon);
        }
    }

    private void DrawFamilyTally(float scale)
    {
        var drawList = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var height = 6f * scale;
        drawList.AddRectFilled(start, start + new Vector2(width, height), ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.08f)), 3f * scale);
        var x = start.X;
        for (var family = BarMenu.NoFamily; family < BarMenu.Ingredients.Length; family++)
        {
            var count = session.CountOfFamily(family);
            if (count == 0)
            {
                continue;
            }

            var segment = width * count / BarMenu.MaximumPortions;
            drawList.AddRectFilled(new Vector2(x, start.Y), new Vector2(x + segment, start.Y + height), ImGui.ColorConvertFloat4ToU32(BarMenu.FamilyColor(family)), 3f * scale);
            x += segment;
        }

        ImGui.Dummy(new Vector2(width, height));
    }
}
