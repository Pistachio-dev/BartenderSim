using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;

namespace BartenderSim;

public sealed class GlassArt
{
    private readonly ITextureProvider textureProvider;
    private readonly string spriteDirectory;

    public GlassArt(ITextureProvider textureProvider, string spriteDirectory)
    {
        this.textureProvider = textureProvider;
        this.spriteDirectory = spriteDirectory;
    }

    public ISharedImmediateTexture Glass(GlassKind kind)
    {
        return textureProvider.GetFromFile(Path.Combine(spriteDirectory, BarMenu.FileName(kind) + ".png"));
    }

    public ISharedImmediateTexture Liquid(GlassKind kind)
    {
        return textureProvider.GetFromFile(Path.Combine(spriteDirectory, BarMenu.FileName(kind) + "_liquid.png"));
    }
}
