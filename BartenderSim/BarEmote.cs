namespace BartenderSim;

public enum BarEmote
{
    Success,
    Failure,
    Shake,
}

public static class BarEmotes
{
    public static string Command(BarEmote emote)
    {
        return emote switch
        {
            BarEmote.Success => "/joy",
            BarEmote.Failure => "/clutchhead",
            _ => "/shakedrink",
        };
    }
}
