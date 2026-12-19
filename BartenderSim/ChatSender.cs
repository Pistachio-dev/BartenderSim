using System.Text;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace BartenderSim;

public enum ChatChannel
{
    JustMe,
    Say,
    Yell,
    Party,
    Alliance,
    FreeCompany,
    Emote,
}

public sealed unsafe class ChatSender : IDisposable
{
    private const string Tag = "BartenderSim";
    private const string MessagePrefix = "[BartenderSim] ";
    private const int MaximumMessageBytes = 500;
    private const AllowedEntities ChatEntities = (AllowedEntities)0x27F;

    private static readonly TimeSpan Spacing = TimeSpan.FromMilliseconds(1200);

    private readonly IFramework framework;
    private readonly IChatGui chatGui;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly Queue<string> pending = new();
    private DateTime lastSent = DateTime.MinValue;

    public ChatSender(IFramework framework, IChatGui chatGui, IClientState clientState, IPluginLog log)
    {
        this.framework = framework;
        this.chatGui = chatGui;
        this.clientState = clientState;
        this.log = log;
        framework.Update += OnUpdate;
    }

    public static string Label(ChatChannel channel)
    {
        return channel switch
        {
            ChatChannel.Say => "Say",
            ChatChannel.Yell => "Yell",
            ChatChannel.Party => "Party",
            ChatChannel.Alliance => "Alliance",
            ChatChannel.FreeCompany => "Free Company",
            ChatChannel.Emote => "Emote",
            _ => "Just me",
        };
    }

    public void Send(string bartender, string action, ChatChannel channel)
    {
        var text = $"{bartender} {action}";
        if (channel == ChatChannel.JustMe || !clientState.IsLoggedIn)
        {
            chatGui.Print(text, Tag);
            return;
        }

        if (channel == ChatChannel.Emote)
        {
            pending.Enqueue(Prefix(channel) + action);
            return;
        }

        pending.Enqueue(Prefix(channel) + MessagePrefix + text);
    }

    public void SendCommand(string command)
    {
        if (!clientState.IsLoggedIn)
        {
            return;
        }

        pending.Enqueue(command);
    }

    public void Dispose()
    {
        framework.Update -= OnUpdate;
        pending.Clear();
    }

    private static string Prefix(ChatChannel channel)
    {
        return channel switch
        {
            ChatChannel.Say => "/s ",
            ChatChannel.Yell => "/y ",
            ChatChannel.Party => "/p ",
            ChatChannel.Alliance => "/a ",
            ChatChannel.FreeCompany => "/fc ",
            ChatChannel.Emote => "/em ",
            _ => string.Empty,
        };
    }

    private void OnUpdate(IFramework updatedFramework)
    {
        if (pending.Count == 0 || DateTime.UtcNow - lastSent < Spacing)
        {
            return;
        }

        var message = pending.Dequeue();
        lastSent = DateTime.UtcNow;
        if (!clientState.IsLoggedIn)
        {
            return;
        }

        try
        {
            SendToServer(message);
        }
        catch (Exception exception)
        {
            log.Error(exception, "Could not send a chat message.");
        }
    }

    private void SendToServer(string message)
    {
        var sanitised = Sanitise(message);
        var bytes = Encoding.UTF8.GetBytes(sanitised);
        if (bytes.Length == 0)
        {
            return;
        }

        if (bytes.Length > MaximumMessageBytes)
        {
            log.Warning($"A chat message was longer than {MaximumMessageBytes} bytes, so it was only shown locally.");
            chatGui.Print(message, Tag);
            return;
        }

        var terminated = new byte[bytes.Length + 1];
        bytes.CopyTo(terminated, 0);
        var text = Utf8String.FromSequence(terminated);
        UIModule.Instance()->ProcessChatBoxEntry(text);
        text->Dtor(true);
    }

    private static string Sanitise(string text)
    {
        var utf8 = Utf8String.FromString(text);
        utf8->SanitizeString(ChatEntities);
        var sanitised = utf8->ToString();
        utf8->Dtor(true);
        return sanitised;
    }
}
