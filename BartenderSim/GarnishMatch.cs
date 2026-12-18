namespace BartenderSim;

public static class GarnishMatch
{
    public static int Count(IReadOnlyList<uint> garnishes)
    {
        var count = 0;
        foreach (var iconId in garnishes)
        {
            if (iconId != 0)
            {
                count++;
            }
        }

        return count;
    }

    public static int Matches(IReadOnlyList<uint> served, IReadOnlyList<uint> wanted)
    {
        var remaining = NonEmpty(wanted);
        var matched = 0;
        foreach (var iconId in served)
        {
            if (iconId != 0 && remaining.Remove(iconId))
            {
                matched++;
            }
        }

        return matched;
    }

    public static void AddUnmatched(IReadOnlyList<uint> from, IReadOnlyList<uint> against, List<uint> into)
    {
        var remaining = NonEmpty(against);
        foreach (var iconId in from)
        {
            if (iconId != 0 && !remaining.Remove(iconId))
            {
                into.Add(iconId);
            }
        }
    }

    public static bool SameSet(IReadOnlyList<uint> first, IReadOnlyList<uint> second)
    {
        var count = Count(first);
        return count == Count(second) && Matches(first, second) == count;
    }

    private static List<uint> NonEmpty(IReadOnlyList<uint> garnishes)
    {
        var list = new List<uint>(garnishes.Count);
        foreach (var iconId in garnishes)
        {
            if (iconId != 0)
            {
                list.Add(iconId);
            }
        }

        return list;
    }
}
