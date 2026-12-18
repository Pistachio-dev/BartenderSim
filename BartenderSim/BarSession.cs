using System.Numerics;

namespace BartenderSim;

public sealed class BarSession
{
    public const uint NoIcon = 0;
    private const double MixSeconds = 1.2;

    private readonly IngredientBook book;
    private readonly RecipeBook recipes;
    private readonly SoundPlayer sounds;
    private readonly Action<DrinkVerdict> serve;
    private readonly Action<BarEmote> emote;
    private readonly List<IngredientRecord> glassContents = new(BarMenu.MaximumPortions);
    private readonly List<uint> servedIds = new(BarMenu.MaximumPortions);
    private readonly IngredientRecord?[] garnishes = new IngredientRecord?[RecipeEntry.GarnishSlots];
    private readonly uint[] servedGarnishes = new uint[RecipeEntry.GarnishSlots];
    private double mixStartTime = double.NaN;
    private double mixDuration = MixSeconds;

    public BarSession(IngredientBook book, RecipeBook recipes, SoundPlayer sounds, Action<DrinkVerdict> serve, Action<BarEmote> emote)
    {
        this.emote = emote;
        this.book = book;
        this.recipes = recipes;
        this.sounds = sounds;
        this.serve = serve;
    }

    public SoundPlayer Sounds => sounds;

    public int PortionCount => glassContents.Count;

    public bool IsGlassFull => glassContents.Count >= BarMenu.MaximumPortions;

    public MixMethod Method { get; private set; } = MixMethod.Build;

    public bool OnIce { get; private set; }

    public bool Rim { get; private set; }

    public bool Strain { get; private set; }

    public const int NoGarnishSlot = -1;

    public GlassKind Glass { get; private set; } = GlassKind.Tumbler;

    public bool IsMixing => !double.IsNaN(mixStartTime);

    public bool Mixed { get; private set; }

    public RecipeEntry? Match { get; private set; }

    public DrinkVerdict? Verdict { get; private set; }

    public double RevealTime { get; private set; }

    public IngredientRecord? Dragged { get; private set; }

    public bool IsDragging => Dragged != null;

    public bool HoveringGlass { get; set; }

    public int HoveredGarnishSlot { get; set; } = NoGarnishSlot;

    public bool HoveringGarnish => HoveredGarnishSlot != NoGarnishSlot;

    public IngredientRecord PortionAt(int index)
    {
        return glassContents[index];
    }

    public bool IsDraggingItem(uint iconId)
    {
        return Dragged != null && Dragged.IconId == iconId;
    }

    public void SetMethod(MixMethod value)
    {
        Method = value;
        ClearResult();
    }

    public void SetOnIce(bool value)
    {
        OnIce = value;
        if (value)
        {
            sounds.Play(SoundEffect.IceClink);
        }

        ClearResult();
    }

    public void SetRim(bool value)
    {
        Rim = value;
        ClearResult();
    }

    public void SetStrain(bool value)
    {
        Strain = value;
        ClearResult();
    }

    public void SetGlass(GlassKind value)
    {
        Glass = value;
        sounds.Play(SoundEffect.GlassClink);
        ClearResult();
    }

    public IngredientRecord? GarnishAt(int slot)
    {
        return garnishes[slot];
    }

    public void SetGarnish(int slot, IngredientRecord item)
    {
        garnishes[slot] = item;
        sounds.PlayGarnish(item.Entry.Type);
        ClearResult();
    }

    public void RemoveGarnish(int slot)
    {
        garnishes[slot] = null;
        ClearResult();
    }

    public void StartDrag(IngredientRecord item)
    {
        Dragged = item;
        sounds.PlayPickUp(item.Entry.Type);
    }

    public void Drop(IngredientRecord item)
    {
        if (HoveringGarnish)
        {
            SetGarnish(HoveredGarnishSlot, item);
        }
        else if (HoveringGlass)
        {
            AddToGlass(item);
        }

        EndDrag();
    }

    public void EndDrag()
    {
        Dragged = null;
    }

    public void AddToGlass(IngredientRecord item)
    {
        if (IsGlassFull)
        {
            return;
        }

        glassContents.Add(item);
        sounds.PlayAddedToGlass(item.Entry.Type);
        ClearResult();
    }

    public void RemoveFromGlass(uint iconId)
    {
        for (var index = glassContents.Count - 1; index >= 0; index--)
        {
            if (glassContents[index].IconId != iconId)
            {
                continue;
            }

            glassContents.RemoveAt(index);
            ClearResult();
            return;
        }
    }

    public int CountInGlass(uint iconId)
    {
        var count = 0;
        foreach (var item in glassContents)
        {
            if (item.IconId == iconId)
            {
                count++;
            }
        }

        return count;
    }

    public int CountOfFamily(int family)
    {
        var count = 0;
        foreach (var item in glassContents)
        {
            if (item.Family == family)
            {
                count++;
            }
        }

        return count;
    }

    public Vector4 MixColor()
    {
        if (glassContents.Count == 0)
        {
            return Vector4.One;
        }

        var sum = Vector4.Zero;
        foreach (var item in glassContents)
        {
            sum += BarMenu.FamilyColor(item.Family);
        }

        var color = sum / glassContents.Count;
        return new Vector4(color.X, color.Y, color.Z, 1f);
    }

    public void StartMix(double now)
    {
        mixStartTime = now;
        mixDuration = MixSeconds;
        if (Method == MixMethod.Build)
        {
            return;
        }

        var mixSound = Method == MixMethod.Shake ? SoundEffect.Shake : SoundEffect.Stir;
        mixDuration = Math.Max(MixSeconds, sounds.LengthSeconds(mixSound));
        sounds.Play(mixSound);
        if (Method == MixMethod.Shake)
        {
            emote(BarEmote.Shake);
        }
    }

    public float MixProgress(double now)
    {
        return (float)((now - mixStartTime) / mixDuration);
    }

    public void FinishMix(double now)
    {
        mixStartTime = double.NaN;
        Mixed = true;
        RevealTime = now;
        servedIds.Clear();
        foreach (var item in glassContents)
        {
            servedIds.Add(item.IconId);
        }

        for (var slot = 0; slot < garnishes.Length; slot++)
        {
            servedGarnishes[slot] = garnishes[slot]?.IconId ?? NoIcon;
        }

        Verdict = DrinkJudge.Judge(recipes.Recipes, servedIds, servedGarnishes, Method, OnIce, Rim, Strain, Glass, IngredientName);
        Match = Verdict.Kind == VerdictKind.Perfect ? Verdict.Recipe : null;
        if (Match != null)
        {
            sounds.Play(SoundEffect.Victory);
            emote(BarEmote.Success);
            return;
        }

        emote(BarEmote.Failure);
    }

    public void Serve(DrinkVerdict drink)
    {
        sounds.Play(SoundEffect.ServeDrink);
        serve(drink);
        EmptyGlass();
    }

    public void PourOut()
    {
        sounds.Play(SoundEffect.ThrowDrink);
        EmptyGlass();
    }

    public void Reconcile(IngredientRecord[] pantry)
    {
        for (var index = glassContents.Count - 1; index >= 0; index--)
        {
            var current = FindIn(pantry, glassContents[index].IconId);
            if (current == null)
            {
                glassContents.RemoveAt(index);
                continue;
            }

            glassContents[index] = current;
        }

        for (var slot = 0; slot < garnishes.Length; slot++)
        {
            var garnish = garnishes[slot];
            if (garnish != null)
            {
                garnishes[slot] = FindIn(pantry, garnish.IconId);
            }
        }

        ClearResult();
    }

    public void ClearResult()
    {
        mixStartTime = double.NaN;
        Mixed = false;
        Match = null;
        Verdict = null;
    }

    private void EmptyGlass()
    {
        glassContents.Clear();
        Array.Clear(garnishes);
        ClearResult();
    }

    private static IngredientRecord? FindIn(IngredientRecord[] pantry, uint iconId)
    {
        foreach (var record in pantry)
        {
            if (record.IconId == iconId)
            {
                return record;
            }
        }

        return null;
    }

    private string IngredientName(uint iconId)
    {
        return book.Find(iconId)?.Entry.Name ?? "a missing ingredient";
    }
}
