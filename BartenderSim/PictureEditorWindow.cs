using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class PictureEditorWindow : Window, IDisposable
{
    private const float CanvasSize = 360f;
    private const float HandleSize = 12f;
    private const float MinimumCropPixels = 8f;
    private const float PreviewScale = 2f;
    private const int BgraDxgiFormat = 87;
    private const int MaximumNameLength = 64;
    private const int MaximumTagLength = 256;
    private const string PictureFilter = "Pictures{.png,.jpg,.jpeg,.bmp,.gif,.tif,.tiff,.webp}";
    private const uint OutsideCropColor = 0xA0000000;
    private const uint CropBorderColor = 0xFFFFF25A;
    private const uint ThirdsColor = 0x55FFFFFF;
    private const uint CanvasColor = 0xFF1E1A24;
    private const float PickerIconSize = 48f;
    private const string IconPickerPopup = "Choose a game icon###BartenderSimPictureIcon";

    private static readonly Guid PngContainer = new("1b7cfaf4-713f-473c-bbcd-6137425faeaf");
    private static readonly int[] OutputSizes = [64, 80, 128, 256];
    private static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);
    private static readonly Vector4 Problem = new(1f, 0.55f, 0.4f, 1f);

    private readonly ITextureProvider textureProvider;
    private readonly ITextureReadbackProvider textureReadback;
    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly string backgroundPath;
    private readonly FileDialogManager fileDialog = new();
    private readonly IconPickerPanel iconPicker;

    private IngredientRecord? replacing;
    private RecipeEntry? recipeTarget;
    private IDalamudTextureWrap? source;
    private Task<IDalamudTextureWrap>? loading;
    private Task<string>? saving;
    private uint savingId;
    private string sourceName = string.Empty;
    private Vector2 sourceSize;
    private Vector2 cropMin;
    private float cropSize;
    private int outputSizeIndex = 1;
    private bool useBackground = true;
    private string name = string.Empty;
    private string tags = string.Empty;
    private IngredientType type = IngredientType.Default;
    private string status = string.Empty;
    private bool statusIsProblem;
    private DragMode dragMode;
    private Vector2 dragStartMouse;
    private Vector2 dragStartCropMin;
    private float dragStartCropSize;
    private bool openIconPicker;
    private bool closeIconPicker;

    public PictureEditorWindow(ITextureProvider textureProvider, ITextureReadbackProvider textureReadback, IngredientBook book, RecipeBook recipes, string backgroundPath)
        : base("Picture###BartenderSimPicture")
    {
        this.textureProvider = textureProvider;
        this.textureReadback = textureReadback;
        this.book = book;
        this.recipes = recipes;
        this.backgroundPath = backgroundPath;
        iconPicker = new IconPickerPanel(textureProvider, "Click to use it as the picture", PickerIconSize, OnIconChosen);
        Size = new Vector2(700, 520);
        SizeCondition = ImGuiCond.FirstUseEver;
        Flags = ImGuiWindowFlags.NoScrollbar;
    }

    private enum DragMode
    {
        None,
        Move,
        Resize,
    }

    public void OpenForNew()
    {
        replacing = null;
        recipeTarget = null;
        outputSizeIndex = 1;
        useBackground = true;
        name = string.Empty;
        tags = "custom";
        type = IngredientType.Default;
        StartOver();
    }

    public void OpenForReplace(IngredientRecord record)
    {
        replacing = record;
        recipeTarget = null;
        outputSizeIndex = 1;
        useBackground = false;
        StartOver();
        sourceName = "Current picture";
        SetStatus("Loading the picture...", false);
        loading = record.ImagePath != null
            ? LoadAsync(record.ImagePath)
            : textureProvider.GetFromGameIcon(new GameIconLookup(record.IconId)).RentAsync();
    }

    public void OpenForRecipe(RecipeEntry recipe)
    {
        replacing = null;
        recipeTarget = recipe;
        outputSizeIndex = 2;
        useBackground = false;
        StartOver();
    }

    public void Dispose()
    {
        source?.Dispose();
        source = null;
    }

    public override void OnClose()
    {
        if (saving != null)
        {
            return;
        }

        Dispose();
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ShowCloseButton = saving == null;
        fileDialog.Draw();
        PollLoading();
        PollSaving();

        ImGui.TextUnformatted(Heading());
        ImGui.SameLine();
        if (ImGui.Button(source == null ? "Choose a picture..." : "Choose another picture..."))
        {
            fileDialog.OpenFileDialog("Choose a picture", PictureFilter, OnFileChosen);
        }

        ImGui.SameLine();
        if (ImGui.Button("Choose a game icon..."))
        {
            openIconPicker = true;
        }

        DrawIconPicker(scale);

        if (source != null)
        {
            ImGui.SameLine();
            ImGui.TextColored(Muted, $"{sourceName} ({(int)sourceSize.X} x {(int)sourceSize.Y})");
        }

        if (status.Length > 0)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(statusIsProblem ? Problem : Muted, status);
            ImGui.PopTextWrapPos();
        }

        if (source == null)
        {
            ImGui.TextColored(Muted, "Pick a picture file (PNG, JPG, BMP, GIF, TIFF or WEBP) or a game icon to start.");
            return;
        }

        DrawCanvas(source, scale);
        ImGui.SameLine();
        ImGui.BeginGroup();
        DrawSidePanel(source, scale);
        ImGui.EndGroup();
    }

    private void DrawCanvas(IDalamudTextureWrap picture, float scale)
    {
        var canvas = new Vector2(CanvasSize * scale);
        var canvasTopLeft = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(canvasTopLeft, canvasTopLeft + canvas, CanvasColor, 6f * scale);

        var imageScale = MathF.Min(canvas.X / sourceSize.X, canvas.Y / sourceSize.Y);
        var imageSize = sourceSize * imageScale;
        var imageTopLeft = canvasTopLeft + ((canvas - imageSize) * 0.5f);
        drawList.AddImage(picture.Handle, imageTopLeft, imageTopLeft + imageSize);

        var cropTopLeft = imageTopLeft + (cropMin * imageScale);
        var cropBottomRight = cropTopLeft + new Vector2(cropSize * imageScale);
        var imageBottomRight = imageTopLeft + imageSize;
        drawList.AddRectFilled(imageTopLeft, new Vector2(imageBottomRight.X, cropTopLeft.Y), OutsideCropColor);
        drawList.AddRectFilled(new Vector2(imageTopLeft.X, cropBottomRight.Y), imageBottomRight, OutsideCropColor);
        drawList.AddRectFilled(new Vector2(imageTopLeft.X, cropTopLeft.Y), new Vector2(cropTopLeft.X, cropBottomRight.Y), OutsideCropColor);
        drawList.AddRectFilled(new Vector2(cropBottomRight.X, cropTopLeft.Y), new Vector2(imageBottomRight.X, cropBottomRight.Y), OutsideCropColor);

        var third = (cropBottomRight - cropTopLeft) / 3f;
        for (var line = 1; line < 3; line++)
        {
            drawList.AddLine(new Vector2(cropTopLeft.X + (third.X * line), cropTopLeft.Y), new Vector2(cropTopLeft.X + (third.X * line), cropBottomRight.Y), ThirdsColor);
            drawList.AddLine(new Vector2(cropTopLeft.X, cropTopLeft.Y + (third.Y * line)), new Vector2(cropBottomRight.X, cropTopLeft.Y + (third.Y * line)), ThirdsColor);
        }

        drawList.AddRect(cropTopLeft, cropBottomRight, CropBorderColor, 0f, ImDrawFlags.None, 2f * scale);
        var handle = new Vector2(HandleSize * scale);
        drawList.AddRectFilled(cropBottomRight - handle, cropBottomRight, CropBorderColor, 2f * scale);

        ImGui.InvisibleButton("##canvas", canvas);
        HandleCanvasInput(imageTopLeft, imageScale, cropBottomRight, handle);
    }

    private void HandleCanvasInput(Vector2 imageTopLeft, float imageScale, Vector2 cropBottomRight, Vector2 handle)
    {
        var mouse = ImGui.GetMousePos();
        var mouseInImage = (mouse - imageTopLeft) / imageScale;

        if (ImGui.IsItemActivated())
        {
            var onHandle = mouse.X >= cropBottomRight.X - (handle.X * 1.5f) && mouse.Y >= cropBottomRight.Y - (handle.Y * 1.5f)
                && mouse.X <= cropBottomRight.X + (handle.X * 0.5f) && mouse.Y <= cropBottomRight.Y + (handle.Y * 0.5f);
            var insideCrop = mouseInImage.X >= cropMin.X && mouseInImage.Y >= cropMin.Y
                && mouseInImage.X <= cropMin.X + cropSize && mouseInImage.Y <= cropMin.Y + cropSize;
            if (onHandle)
            {
                dragMode = DragMode.Resize;
            }
            else
            {
                dragMode = DragMode.Move;
                if (!insideCrop)
                {
                    cropMin = mouseInImage - new Vector2(cropSize * 0.5f);
                    ClampCrop();
                }
            }

            dragStartMouse = mouse;
            dragStartCropMin = cropMin;
            dragStartCropSize = cropSize;
        }

        if (ImGui.IsItemActive())
        {
            var delta = (mouse - dragStartMouse) / imageScale;
            if (dragMode == DragMode.Move)
            {
                cropMin = dragStartCropMin + delta;
            }
            else if (dragMode == DragMode.Resize)
            {
                cropMin = dragStartCropMin;
                var room = MathF.Min(sourceSize.X - cropMin.X, sourceSize.Y - cropMin.Y);
                cropSize = MathF.Min(dragStartCropSize + MathF.Max(delta.X, delta.Y), room);
            }

            ClampCrop();
        }
        else
        {
            dragMode = DragMode.None;
        }

        if (ImGui.IsItemHovered())
        {
            var wheel = ImGui.GetIO().MouseWheel;
            if (wheel != 0f)
            {
                ZoomCrop(wheel > 0f ? 0.9f : 1.1f);
            }

            if (dragMode == DragMode.None)
            {
                ImGui.SetTooltip("Drag the box to move it, drag its corner to resize it,\nor scroll to zoom in and out.");
            }
        }
    }

    private void DrawSidePanel(IDalamudTextureWrap picture, float scale)
    {
        var outputSize = OutputSizes[outputSizeIndex];
        ImGui.TextUnformatted("Result");
        var previewSize = new Vector2(80f * PreviewScale * scale);
        DrawResultPreview(picture, previewSize);
        ImGui.SameLine();
        DrawResultPreview(picture, new Vector2(outputSize * scale));

        ImGui.SetNextItemWidth(180f * scale);
        var cropPixels = (int)MathF.Round(cropSize);
        var largest = (int)MathF.Min(sourceSize.X, sourceSize.Y);
        if (ImGui.SliderInt("Crop size", ref cropPixels, (int)MinimumCropPixels, largest))
        {
            var center = cropMin + new Vector2(cropSize * 0.5f);
            cropSize = cropPixels;
            cropMin = center - new Vector2(cropSize * 0.5f);
            ClampCrop();
        }

        if (ImGui.Button("Fit the whole picture"))
        {
            FitWhole();
        }

        ImGui.SetNextItemWidth(180f * scale);
        if (ImGui.BeginCombo("Picture size", $"{outputSize} x {outputSize}"))
        {
            for (var index = 0; index < OutputSizes.Length; index++)
            {
                if (ImGui.Selectable($"{OutputSizes[index]} x {OutputSizes[index]}", index == outputSizeIndex))
                {
                    outputSizeIndex = index;
                }
            }

            ImGui.EndCombo();
        }

        ImGui.Checkbox("Put it on the game icon background", ref useBackground);

        if (IsNewIngredient)
        {
            ImGui.Spacing();
            ImGui.SetNextItemWidth(240f * scale);
            ImGui.InputTextWithHint("Name", "Ingredient name", ref name, MaximumNameLength);
            ImGui.SetNextItemWidth(240f * scale);
            ImGui.InputTextWithHint("Tags", "fruit, sweet", ref tags, MaximumTagLength);
            ImGui.SetNextItemWidth(240f * scale);
            if (ImGui.BeginCombo("Type", BarMenu.Label(type)))
            {
                for (var option = IngredientType.Default; option <= IngredientType.Chopped; option++)
                {
                    if (ImGui.Selectable(BarMenu.Label(option), type == option))
                    {
                        type = option;
                    }
                }

                ImGui.EndCombo();
            }
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + (300f * scale));
            ImGui.TextColored(Muted, "A category tag (liquor, beer, wine, juice, virgin or garnish) sets its color and filter in Bartender Sim.");
            ImGui.PopTextWrapPos();
        }

        ImGui.Spacing();
        ImGui.BeginDisabled(saving != null);
        if (ImGui.Button(IsNewIngredient ? "Add ingredient" : "Use this picture"))
        {
            StartSaving(picture, outputSize);
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            IsOpen = false;
        }

        ImGui.EndDisabled();
    }

    private void DrawResultPreview(IDalamudTextureWrap picture, Vector2 size)
    {
        var topLeft = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        if (useBackground)
        {
            var background = textureProvider.GetFromFileAbsolute(backgroundPath).GetWrapOrEmpty();
            drawList.AddImage(background.Handle, topLeft, topLeft + size);
        }
        else
        {
            drawList.AddRectFilled(topLeft, topLeft + size, CanvasColor);
        }

        var uvMin = cropMin / sourceSize;
        var uvMax = (cropMin + new Vector2(cropSize)) / sourceSize;
        drawList.AddImage(picture.Handle, topLeft, topLeft + size, uvMin, uvMax);
        ImGui.Dummy(size);
    }

    private void DrawIconPicker(float scale)
    {
        if (openIconPicker)
        {
            openIconPicker = false;
            ImGui.OpenPopup(IconPickerPopup);
        }

        ImGui.SetNextWindowSize(new Vector2(720f * scale, 480f * scale), ImGuiCond.Appearing);
        if (!ImGui.BeginPopupModal(IconPickerPopup))
        {
            return;
        }

        var pickerHeight = ImGui.GetContentRegionAvail().Y - ImGui.GetFrameHeightWithSpacing();
        if (ImGui.BeginChild("##pickerArea", new Vector2(0, pickerHeight)))
        {
            iconPicker.Draw();
        }

        ImGui.EndChild();
        if (ImGui.Button("Cancel") || closeIconPicker)
        {
            closeIconPicker = false;
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private void OnIconChosen(uint iconId)
    {
        sourceName = $"Game icon {iconId}";
        useBackground = false;
        SetStatus("Loading the icon...", false);
        loading = textureProvider.GetFromGameIcon(new GameIconLookup(iconId)).RentAsync();
        closeIconPicker = true;
    }

    private void OnFileChosen(bool chosen, string path)
    {
        if (!chosen)
        {
            return;
        }

        sourceName = Path.GetFileName(path);
        SetStatus("Loading the picture...", false);
        loading = LoadAsync(path);
    }

    private async Task<IDalamudTextureWrap> LoadAsync(string path)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        return await textureProvider.CreateFromImageAsync(bytes, path);
    }

    private void PollLoading()
    {
        if (loading == null || !loading.IsCompleted)
        {
            return;
        }

        var finished = loading;
        loading = null;
        if (!finished.IsCompletedSuccessfully)
        {
            SetStatus($"Could not open that picture: {finished.Exception?.GetBaseException().Message}", true);
            return;
        }

        source?.Dispose();
        source = finished.Result;
        sourceSize = new Vector2(source.Width, source.Height);
        FitWhole();
        SetStatus(string.Empty, false);
    }

    private void StartSaving(IDalamudTextureWrap picture, int outputSize)
    {
        savingId = replacing?.IconId ?? book.NextCustomId();
        var path = recipeTarget != null ? recipes.NewPicturePath() : book.NewImagePath(savingId);
        SetStatus("Saving...", false);
        saving = SaveAsync(picture, cropMin, cropSize, outputSize, useBackground, path);
    }

    private async Task<string> SaveAsync(IDalamudTextureWrap picture, Vector2 crop, float size, int outputSize, bool withBackground, string path)
    {
        var arguments = new TextureModificationArgs { DxgiFormat = BgraDxgiFormat };
        var (specification, pixels) = await textureReadback.GetRawImageAsync(picture, arguments, leaveWrapOpen: true);
        var output = PictureResampler.CropSquare(pixels, specification.Width, specification.Height, specification.Pitch, crop, size, outputSize);

        if (withBackground)
        {
            using var backgroundWrap = await textureProvider.GetFromFileAbsolute(backgroundPath).RentAsync();
            var (backgroundSpecification, backgroundPixels) = await textureReadback.GetRawImageAsync(backgroundWrap, arguments, leaveWrapOpen: true);
            var background = PictureResampler.CropSquare(
                backgroundPixels,
                backgroundSpecification.Width,
                backgroundSpecification.Height,
                backgroundSpecification.Pitch,
                Vector2.Zero,
                backgroundSpecification.Width,
                outputSize);
            PictureResampler.PlaceOver(output, background);
        }

        using var result = textureProvider.CreateFromRaw(RawImageSpecification.Bgra32(outputSize, outputSize), output);
        await textureReadback.SaveToFileAsync(result, PngContainer, path, null, leaveWrapOpen: true);
        return path;
    }

    private void PollSaving()
    {
        if (saving == null || !saving.IsCompleted)
        {
            return;
        }

        var finished = saving;
        saving = null;
        if (!finished.IsCompletedSuccessfully)
        {
            SetStatus($"Could not save the picture: {finished.Exception?.GetBaseException().Message}", true);
            return;
        }

        if (recipeTarget != null)
        {
            recipes.SetPicture(recipeTarget, finished.Result);
        }
        else if (replacing != null)
        {
            book.ReplaceImage(replacing, finished.Result);
        }
        else
        {
            book.AddCustom(savingId, name, tags, type, finished.Result);
        }

        IsOpen = false;
        Dispose();
    }

    private bool IsNewIngredient => replacing == null && recipeTarget == null;

    private string Heading()
    {
        if (recipeTarget != null)
        {
            return $"Picture for the recipe {recipeTarget.Name}";
        }

        return replacing == null ? "New ingredient" : $"New picture for {replacing.Entry.Name}";
    }

    private void StartOver()
    {
        Dispose();
        loading = null;
        sourceName = string.Empty;
        SetStatus(string.Empty, false);
        IsOpen = true;
    }

    private void FitWhole()
    {
        cropSize = MathF.Min(sourceSize.X, sourceSize.Y);
        cropMin = (sourceSize - new Vector2(cropSize)) * 0.5f;
    }

    private void ZoomCrop(float factor)
    {
        var center = cropMin + new Vector2(cropSize * 0.5f);
        cropSize *= factor;
        cropMin = center - new Vector2(cropSize * 0.5f);
        ClampCrop();
    }

    private void ClampCrop()
    {
        var largest = MathF.Min(sourceSize.X, sourceSize.Y);
        cropSize = Math.Clamp(cropSize, MathF.Min(MinimumCropPixels, largest), largest);
        cropMin = Vector2.Clamp(cropMin, Vector2.Zero, sourceSize - new Vector2(cropSize));
    }

    private void SetStatus(string message, bool isProblem)
    {
        status = message;
        statusIsProblem = isProblem;
    }
}
