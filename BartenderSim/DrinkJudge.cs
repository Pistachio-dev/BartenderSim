namespace BartenderSim;

public enum VerdictKind
{
    Perfect,
    WrongIngredients,
    ForgotIce,
    PersonalTouch,
    Unknown,
    Custom,
}

public sealed record DrinkVerdict(VerdictKind Kind, RecipeEntry? Recipe, string Fault, string Advice, string CustomName = "");

public static class DrinkJudge
{
    private const float PreparationPenalty = 0.1f;

    public static DrinkVerdict Judge(
        IReadOnlyList<RecipeEntry> recipes,
        IReadOnlyList<uint> glassContents,
        IReadOnlyList<uint> garnish,
        MixMethod method,
        bool onIce,
        bool rim,
        bool strain,
        GlassKind glass,
        Func<uint, string> nameOf)
    {
        var served = CountIngredients(glassContents);
        RecipeEntry? closest = null;
        var bestScore = float.MaxValue;
        foreach (var recipe in recipes)
        {
            if (recipe.Ingredients.Count == 0 || SharedPortions(recipe, served, garnish) == 0)
            {
                continue;
            }

            var score = IngredientDistance(recipe, served, garnish) + PreparationDistance(recipe, method, onIce, rim, strain, glass);
            if (score < bestScore)
            {
                bestScore = score;
                closest = recipe;
            }
        }

        if (closest == null)
        {
            return new DrinkVerdict(VerdictKind.Unknown, null, string.Empty, string.Empty);
        }

        if (IngredientDistance(closest, served, garnish) > 0)
        {
            return new DrinkVerdict(VerdictKind.WrongIngredients, closest, IngredientFault(closest, glassContents, served, garnish, nameOf), string.Empty);
        }

        if (closest.OnIce && !onIce)
        {
            return new DrinkVerdict(VerdictKind.ForgotIce, closest, string.Empty, string.Empty);
        }

        if (closest.Method != method || closest.OnIce != onIce || closest.Rim != rim || closest.Strain != strain || closest.Glass != glass)
        {
            return new DrinkVerdict(VerdictKind.PersonalTouch, closest, string.Empty, PreparationAdvice(closest, method, onIce, rim, strain, glass));
        }

        return new DrinkVerdict(VerdictKind.Perfect, closest, string.Empty, string.Empty);
    }

    public static DrinkVerdict Custom(string name)
    {
        return new DrinkVerdict(VerdictKind.Custom, null, string.Empty, string.Empty, name);
    }

    public static string ChatLine(string bartender, DrinkVerdict verdict)
    {
        if (verdict.Kind == VerdictKind.Custom)
        {
            return $"{bartender} mixes {WithArticle(verdict.CustomName)}, an original creation!";
        }

        if (verdict.Recipe == null)
        {
            return $"{bartender} mixes something nobody has a name for.";
        }

        var drink = WithArticle(verdict.Recipe.Name);
        return verdict.Kind switch
        {
            VerdictKind.Perfect => $"{bartender} successfully mixes {drink}!",
            VerdictKind.WrongIngredients => $"{bartender} mixes {drink}, but {verdict.Fault}.",
            VerdictKind.ForgotIce => $"{bartender} mixes {drink}, but forgot the ice. How careless!",
            _ => $"{bartender} mixes {drink} with... a personal touch.",
        };
    }

    public static string PanelNote(DrinkVerdict verdict)
    {
        return verdict.Kind switch
        {
            VerdictKind.WrongIngredients => $"Close, but {verdict.Fault}.",
            VerdictKind.ForgotIce => "Close, but you forgot the ice.",
            VerdictKind.PersonalTouch => $"Right ingredients. Next time, {verdict.Advice}.",
            VerdictKind.Unknown => "Nothing on the menu is close to this.",
            _ => string.Empty,
        };
    }

    public static string WithArticle(string name)
    {
        if (name.Length == 0)
        {
            return "a drink";
        }

        var first = char.ToUpperInvariant(name[0]);
        var vowel = first == 'A' || first == 'E' || first == 'I' || first == 'O' || first == 'U';
        return vowel ? $"an {name}" : $"a {name}";
    }

    private static Dictionary<uint, int> CountIngredients(IReadOnlyList<uint> glassContents)
    {
        var counts = new Dictionary<uint, int>();
        foreach (var iconId in glassContents)
        {
            counts[iconId] = counts.GetValueOrDefault(iconId) + 1;
        }

        return counts;
    }

    private static int SharedPortions(RecipeEntry recipe, Dictionary<uint, int> served, IReadOnlyList<uint> garnish)
    {
        var shared = 0;
        foreach (var part in recipe.Ingredients)
        {
            shared += Math.Min(part.Count, served.GetValueOrDefault(part.IconId));
        }

        return shared + GarnishMatch.Matches(garnish, recipe.Garnishes());
    }

    private static float IngredientDistance(RecipeEntry recipe, Dictionary<uint, int> served, IReadOnlyList<uint> garnish)
    {
        var distance = 0;
        foreach (var part in recipe.Ingredients)
        {
            distance += Math.Abs(part.Count - served.GetValueOrDefault(part.IconId));
        }

        foreach (var (iconId, count) in served)
        {
            if (recipe.CountOf(iconId) == 0)
            {
                distance += count;
            }
        }

        var recipeGarnish = recipe.Garnishes();
        distance += GarnishMatch.Count(garnish) + GarnishMatch.Count(recipeGarnish) - (2 * GarnishMatch.Matches(garnish, recipeGarnish));
        return distance;
    }

    private static float PreparationDistance(RecipeEntry recipe, MixMethod method, bool onIce, bool rim, bool strain, GlassKind glass)
    {
        var distance = 0f;
        if (recipe.Method != method)
        {
            distance += PreparationPenalty;
        }

        if (recipe.OnIce != onIce)
        {
            distance += PreparationPenalty;
        }

        if (recipe.Rim != rim)
        {
            distance += PreparationPenalty;
        }

        if (recipe.Strain != strain)
        {
            distance += PreparationPenalty;
        }

        if (recipe.Glass != glass)
        {
            distance += PreparationPenalty;
        }

        return distance;
    }

    private static string IngredientFault(RecipeEntry recipe, IReadOnlyList<uint> glassContents, Dictionary<uint, int> served, IReadOnlyList<uint> garnish, Func<uint, string> nameOf)
    {
        var faults = new List<string>();
        var listed = new HashSet<uint>();
        foreach (var iconId in glassContents)
        {
            if (served[iconId] > recipe.CountOf(iconId) && listed.Add(iconId))
            {
                faults.Add($"with extra {nameOf(iconId)}");
            }
        }

        var recipeGarnish = recipe.Garnishes();
        var unmatched = new List<uint>(RecipeEntry.GarnishSlots);
        GarnishMatch.AddUnmatched(garnish, recipeGarnish, unmatched);
        foreach (var extra in unmatched)
        {
            if (listed.Add(extra))
            {
                faults.Add($"with extra {nameOf(extra)}");
            }
        }

        foreach (var part in recipe.Ingredients)
        {
            var count = served.GetValueOrDefault(part.IconId);
            if (count == 0)
            {
                faults.Add($"without {nameOf(part.IconId)}");
            }
            else if (count < part.Count)
            {
                faults.Add($"with less {nameOf(part.IconId)}");
            }
        }

        unmatched.Clear();
        GarnishMatch.AddUnmatched(recipeGarnish, garnish, unmatched);
        foreach (var missing in unmatched)
        {
            faults.Add($"without {nameOf(missing)}");
        }

        return JoinWithAnd(faults);
    }

    private static string PreparationAdvice(RecipeEntry recipe, MixMethod method, bool onIce, bool rim, bool strain, GlassKind glass)
    {
        var advice = new List<string>();
        if (recipe.Method != method)
        {
            advice.Add(recipe.Method switch
            {
                MixMethod.Build => "build it in the glass",
                MixMethod.Stir => "stir it",
                _ => "shake it",
            });
        }

        if (recipe.Glass != glass)
        {
            advice.Add($"serve it in {WithArticle(BarMenu.Label(recipe.Glass).ToLowerInvariant())}");
        }

        if (!recipe.OnIce && onIce)
        {
            advice.Add("leave out the ice");
        }

        if (recipe.Strain != strain)
        {
            advice.Add(recipe.Strain ? "strain it" : "don't strain it");
        }

        if (recipe.Rim != rim)
        {
            advice.Add(recipe.Rim ? "rim the glass" : "skip the rim");
        }

        return JoinWithAnd(advice);
    }

    private static string JoinWithAnd(List<string> parts)
    {
        if (parts.Count <= 1)
        {
            return parts.Count == 0 ? string.Empty : parts[0];
        }

        return $"{string.Join(", ", parts.GetRange(0, parts.Count - 1))} and {parts[^1]}";
    }
}
