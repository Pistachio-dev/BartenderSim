using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace BartenderSim;

public sealed class SettingsWindow : Window
{
    private const float SliderWidth = 220f;
    private const float WrapWidth = 360f;

    private static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly Configuration configuration;
    private readonly SoundPlayer sounds;

    public SettingsWindow(IDalamudPluginInterface pluginInterface, Configuration configuration, SoundPlayer sounds)
        : base("Bartender Sim settings###BartenderSimSettings", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.pluginInterface = pluginInterface;
        this.configuration = configuration;
        this.sounds = sounds;
    }

    public override void Draw()
    {
        ImGui.TextUnformatted("Sound");
        var percent = (int)MathF.Round(configuration.SoundVolume * 100f);
        ImGui.SetNextItemWidth(SliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderInt("Volume", ref percent, 0, 100, "%d%%"))
        {
            configuration.SoundVolume = percent / 100f;
            sounds.SetVolume(configuration.SoundVolume);
        }

        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            pluginInterface.SavePluginConfig(configuration);
            sounds.Play(SoundEffect.GlassClink);
        }

        ImGui.TextColored(Muted, "Controls every sound Bartender Sim plays.");

        ImGui.Spacing();
        ImGui.TextUnformatted("Chat");
        ImGui.SetNextItemWidth(SliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.BeginCombo("Serve message channel", ChatSender.Label(configuration.ChatChannel)))
        {
            for (var channel = ChatChannel.JustMe; channel <= ChatChannel.FreeCompany; channel++)
            {
                if (ImGui.Selectable(ChatSender.Label(channel), configuration.ChatChannel == channel))
                {
                    configuration.ChatChannel = channel;
                    pluginInterface.SavePluginConfig(configuration);
                }
            }

            ImGui.EndCombo();
        }

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + (WrapWidth * ImGuiHelpers.GlobalScale));
        ImGui.TextColored(Muted, configuration.ChatChannel == ChatChannel.JustMe
            ? "The serve message only shows in your own chat."
            : "The serve message is sent as a real chat message that other players can see.");
        ImGui.PopTextWrapPos();

        ImGui.Spacing();
        ImGui.TextUnformatted("Emotes");
        var playEmotes = configuration.PlayEmotes;
        if (ImGui.Checkbox("Play emotes while mixing", ref playEmotes))
        {
            configuration.PlayEmotes = playEmotes;
            pluginInterface.SavePluginConfig(configuration);
        }

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + (WrapWidth * ImGuiHelpers.GlobalScale));
        ImGui.TextColored(Muted, "Your character uses /shakedrink when shaking, /joy for a perfect drink and /clutchhead for anything else. Other players nearby can see them.");
        ImGui.PopTextWrapPos();
    }
}
