using Dalamud.Plugin.Services;
using NAudio.Vorbis;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace BartenderSim;

public enum SoundEffect
{
    GlassClink,
    Pour,
    Chop,
    Herb,
    Stir,
    Shake,
    IceClink,
    BottlePick,
    Grab,
    Plop,
    Victory,
    ThrowDrink,
    ServeDrink,
}

public sealed class SoundPlayer : IDisposable
{
    private const int SampleRate = 44100;
    private const int Channels = 1;
    private const int BufferMilliseconds = 40;
    private const int BufferCount = 2;

    private static readonly string[][] FileNames =
    [
        ["glass_clink_1", "glass_clink_2"],
        ["pour"],
        ["chop"],
        ["herb"],
        ["stir"],
        ["shake"],
        ["ice_clink"],
        ["bottle_pick"],
        ["grab"],
        ["plop"],
        ["victory_fanfare"],
        ["throw_drink"],
        ["serve_drink"],
    ];

    private readonly float[][][] clips;
    private readonly MixingSampleProvider? mixer;
    private readonly WaveOut? output;
    private readonly VolumeSampleProvider? master;
    private readonly Random random = new();

    public SoundPlayer(string directory, float volume, IPluginLog log)
    {
        clips = new float[FileNames.Length][][];
        for (var effect = 0; effect < FileNames.Length; effect++)
        {
            clips[effect] = LoadVariants(directory, FileNames[effect], log);
        }

        try
        {
            mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels)) { ReadFully = true };
            output = new WaveOut { BufferMilliseconds = BufferMilliseconds, NumberOfBuffers = BufferCount };
            master = new VolumeSampleProvider(mixer) { Volume = Math.Clamp(volume, 0f, 1f) };
            output.Init(master);
            output.Play();
        }
        catch (Exception exception)
        {
            log.Warning(exception, "Could not open an audio output, so Bartender Sim will stay silent.");
            output?.Dispose();
            output = null;
            mixer = null;
        }
    }

    public void SetVolume(float volume)
    {
        if (master != null)
        {
            master.Volume = Math.Clamp(volume, 0f, 1f);
        }
    }

    public double LengthSeconds(SoundEffect effect)
    {
        var longest = 0;
        foreach (var clip in clips[(int)effect])
        {
            longest = Math.Max(longest, clip.Length);
        }

        return longest / (double)(SampleRate * Channels);
    }

    public void Play(SoundEffect effect)
    {
        if (mixer == null)
        {
            return;
        }

        var variants = clips[(int)effect];
        if (variants.Length == 0)
        {
            return;
        }

        var clip = variants[random.Next(variants.Length)];
        mixer.AddMixerInput(new ClipSampleProvider(clip, mixer.WaveFormat));
    }

    public void PlayPickUp(IngredientType type)
    {
        Play(type == IngredientType.Bottled ? SoundEffect.BottlePick : SoundEffect.Grab);
    }

    public void PlayAddedToGlass(IngredientType type)
    {
        Play(type == IngredientType.Bottled ? SoundEffect.Pour : SoundEffect.Plop);
    }

    public void PlayGarnish(IngredientType type)
    {
        var effect = type switch
        {
            IngredientType.Bottled => SoundEffect.Pour,
            IngredientType.Chopped => SoundEffect.Chop,
            _ => SoundEffect.Herb,
        };
        Play(effect);
    }

    public void Dispose()
    {
        output?.Stop();
        output?.Dispose();
    }

    private static float[][] LoadVariants(string directory, string[] names, IPluginLog log)
    {
        var loaded = new List<float[]>();
        foreach (var name in names)
        {
            var path = Path.Combine(directory, name + ".ogg");
            try
            {
                using var reader = new VorbisWaveReader(path);
                if (reader.WaveFormat.SampleRate != SampleRate || reader.WaveFormat.Channels != Channels)
                {
                    log.Warning($"Skipping {path}: it must be {SampleRate} Hz mono.");
                    continue;
                }

                loaded.Add(ReadAll(reader));
            }
            catch (Exception exception)
            {
                log.Warning(exception, $"Could not load the sound {path}.");
            }
        }

        return loaded.ToArray();
    }

    private static float[] ReadAll(ISampleProvider reader)
    {
        var samples = new List<float>();
        var buffer = new float[SampleRate];
        int read;
        while ((read = reader.Read(buffer.AsSpan())) > 0)
        {
            for (var index = 0; index < read; index++)
            {
                samples.Add(buffer[index]);
            }
        }

        return samples.ToArray();
    }

    private sealed class ClipSampleProvider : ISampleProvider
    {
        private readonly float[] clip;
        private int position;

        public ClipSampleProvider(float[] clip, WaveFormat format)
        {
            this.clip = clip;
            WaveFormat = format;
        }

        public WaveFormat WaveFormat { get; }

        public int Read(Span<float> buffer)
        {
            var available = Math.Min(buffer.Length, clip.Length - position);
            clip.AsSpan(position, available).CopyTo(buffer);
            position += available;
            return available;
        }
    }
}
