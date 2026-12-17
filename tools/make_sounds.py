import os
import shutil
import sys

import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt

RATE = 44100
OUT = sys.argv[1]
BOTTLE = sys.argv[2]
rng = np.random.default_rng(20261217)


def seconds(length):
    return np.arange(int(length * RATE)) / RATE


def band(signal, low, high, order=4):
    sos = butter(order, [low, high], btype="bandpass", fs=RATE, output="sos")
    return sosfilt(sos, signal)


def lowpass(signal, cutoff, order=4):
    return sosfilt(butter(order, cutoff, btype="lowpass", fs=RATE, output="sos"), signal)


def highpass(signal, cutoff, order=4):
    return sosfilt(butter(order, cutoff, btype="highpass", fs=RATE, output="sos"), signal)


def noise(length):
    return rng.standard_normal(int(length * RATE))


def place(target, sound, start):
    begin = int(start * RATE)
    end = min(len(target), begin + len(sound))
    target[begin:end] += sound[: end - begin]


def room(signal, wet=0.12, length=0.35):
    tail = noise(length) * np.exp(-seconds(length) / (length / 6))
    tail = lowpass(tail, 6000)
    tail /= np.sqrt(np.sum(tail ** 2))
    wet_signal = np.convolve(signal, tail)[: len(signal)]
    return signal + wet * wet_signal


def fade(signal, fade_in=0.003, fade_out=0.05):
    result = signal.copy()
    count_in = max(1, int(fade_in * RATE))
    count_out = max(1, int(fade_out * RATE))
    result[:count_in] *= np.linspace(0, 1, count_in)
    result[-count_out:] *= np.linspace(1, 0, count_out)
    return result


def finish(signal, peak_db):
    signal = signal - np.mean(signal)
    signal = fade(signal)
    signal = signal / np.max(np.abs(signal)) * (10 ** (peak_db / 20))
    return signal


def ring(frequencies, amplitudes, decays, length, detune=0.0025):
    time = seconds(length)
    result = np.zeros_like(time)
    for frequency, amplitude, decay in zip(frequencies, amplitudes, decays):
        phase = rng.uniform(0, 2 * np.pi)
        beat = np.sin(2 * np.pi * frequency * (1 + detune) * time + phase)
        tone = np.sin(2 * np.pi * frequency * time + phase) + 0.6 * beat
        result += amplitude * tone * np.exp(-time / decay)
    return result


def tick(length=0.004, low=2500, high=12000):
    burst = noise(length) * np.exp(-seconds(length) / (length / 4))
    return band(burst, low, high, 2)


def glass_hit(fundamental, length=1.3, strength=1.0, decay=1.0):
    ratios = [1.0, 2.32, 4.25, 6.63]
    amplitudes = [1.0, 0.45, 0.22, 0.1]
    decays = [0.9 * decay, 0.45 * decay, 0.22 * decay, 0.1 * decay]
    body = ring([fundamental * ratio for ratio in ratios], amplitudes, decays, length)
    hit = np.zeros_like(body)
    place(hit, tick() * 3.0, 0)
    taper = np.ones_like(body)
    tail = int(len(body) * 0.35)
    taper[-tail:] = 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, tail))
    return strength * (body + hit) * taper


def glass_clink(fundamental, second=None):
    length = 1.8
    result = np.zeros(int(length * RATE))
    place(result, glass_hit(fundamental, 1.7, 1.0, 0.6), 0)
    if second is not None:
        place(result, glass_hit(second, 1.6, 0.45, 0.5), 0.085)
    return finish(room(result), -3)


def bubble(frequency, length=0.03):
    time = seconds(length)
    rise = frequency * (1 + 1.8 * time / length)
    phase = 2 * np.pi * np.cumsum(rise) / RATE
    return np.sin(phase) * np.exp(-time / (length / 4))


def pour(length, start_pitch, end_pitch, density):
    time = seconds(length)
    stream = noise(length)
    wobble = lowpass(rng.standard_normal(len(time)), 12, 2)
    wobble /= np.max(np.abs(wobble))
    flutter = 0.8 + 0.2 * wobble
    resonance = np.zeros_like(time)
    for low, high in ((400, 900), (900, 1800), (1800, 3600)):
        resonance += band(stream, low, high)
    filling = band(stream, 700, 1600) * (time / length)
    result = 0.3 * resonance * flutter + 0.25 * filling
    count = int(density * length)
    for _ in range(count):
        start = rng.uniform(0, length - 0.05)
        progress = start / length
        pitch = start_pitch + (end_pitch - start_pitch) * progress
        place(result, bubble(pitch * rng.uniform(0.75, 1.3), rng.uniform(0.015, 0.04)) * rng.uniform(0.3, 1.0), start)
    swell = np.minimum(1, time / 0.08) * np.minimum(1, (length - time) / 0.25)
    return finish(room(result * swell, 0.18), -4)


def chop():
    length = 0.45
    time = seconds(length)
    thump_frequency = 140 * np.exp(-time / 0.05) + 70
    thump = np.sin(2 * np.pi * np.cumsum(thump_frequency) / RATE) * np.exp(-time / 0.045)
    knock = band(noise(length), 700, 2600) * np.exp(-time / 0.025)
    snap = highpass(noise(length), 4500) * np.exp(-time / 0.008)
    blade = np.zeros_like(time)
    place(blade, tick(0.003, 3000, 14000) * 2.0, 0)
    result = 1.0 * thump + 0.7 * knock + 0.35 * snap + blade
    return finish(room(result, 0.1), -3)


def herb():
    length = 0.6
    result = np.zeros(int(length * RATE))
    for _ in range(14):
        start = abs(rng.normal(0.05, 0.05))
        grain_length = rng.uniform(0.01, 0.04)
        grain = band(noise(grain_length), 1200, 5000, 2) * np.hanning(int(grain_length * RATE))
        place(result, grain * rng.uniform(0.2, 1.0), start)
    landing = lowpass(noise(length), 1800) * np.exp(-seconds(length) / 0.06)
    result += 0.6 * landing
    return finish(room(result, 0.08), -12)


def stir():
    length = 2.2
    time = seconds(length)
    turns_per_second = 2.2
    swirl = 0.5 - 0.5 * np.cos(2 * np.pi * turns_per_second * time)
    liquid = band(noise(length), 300, 2200) * (0.25 + 0.75 * swirl)
    result = 0.28 * liquid
    turn = 0.0
    while turn < length - 0.2:
        place(result, glass_hit(rng.uniform(2600, 3400), 0.45, rng.uniform(0.2, 0.45), 0.12), turn + rng.uniform(0.0, 0.05))
        if rng.uniform() < 0.6:
            place(result, glass_hit(rng.uniform(3000, 3800), 0.35, rng.uniform(0.1, 0.25), 0.1), turn + 0.23)
        turn += 1 / turns_per_second
    swell = np.minimum(1, time / 0.15) * np.minimum(1, (length - time) / 0.3)
    return finish(room(result * swell, 0.15), -5)


def shaker():
    length = 2.0
    result = np.zeros(int(length * RATE))
    shakes_per_second = 6.5
    impact_time = 0.04
    index = 0
    while impact_time < length - 0.25:
        loudness = (1.0 if index % 2 == 0 else 0.75) * rng.uniform(0.85, 1.0)
        tin = ring([880, 2130, 3720, 5310], [1.0, 0.6, 0.35, 0.2], [0.06, 0.04, 0.03, 0.02], 0.25, 0.004)
        place(result, tin * loudness * 0.6, impact_time)
        for _ in range(18):
            grain = glass_hit(rng.uniform(2200, 5200), 0.08, rng.uniform(0.05, 0.25), 0.05)
            place(result, grain * loudness, impact_time + abs(rng.normal(0, 0.012)))
        rattle = band(noise(0.09), 1500, 7000) * np.exp(-seconds(0.09) / 0.025)
        place(result, rattle * loudness * 0.9, impact_time)
        impact_time += 1 / (2 * shakes_per_second) * rng.uniform(0.93, 1.07)
        index += 1
    swell = np.minimum(1, seconds(length) / 0.05) * np.minimum(1, (length - seconds(length)) / 0.2)
    return finish(room(result * swell, 0.12), -4)


def ice_clink():
    length = 1.0
    result = np.zeros(int(length * RATE))
    place(result, glass_hit(2650, 0.95, 1.0, 0.35), 0)
    tock = band(noise(0.03), 1000, 4500) * np.exp(-seconds(0.03) / 0.006)
    place(result, tock * 1.5, 0)
    place(result, glass_hit(2650, 0.8, 0.35, 0.28), 0.075)
    place(result, tock * 0.5, 0.075)
    place(result, glass_hit(3900, 0.5, 0.15, 0.15), 0.12)
    return finish(room(result, 0.12), -4)


os.makedirs(OUT, exist_ok=True)
sounds = {
    "glass_clink_1": glass_clink(1450),
    "glass_clink_2": glass_clink(1850),
    "glass_clink_3": glass_clink(1600, 2050),
    "pour_1": pour(1.2, 500, 1100, 55),
    "pour_2": pour(1.6, 420, 950, 45),
    "pour_3": pour(0.8, 650, 1300, 70),
    "chop": chop(),
    "herb": herb(),
    "stir": stir(),
    "shake": shaker(),
    "ice_clink": ice_clink(),
}

for name, samples in sounds.items():
    sf.write(os.path.join(OUT, name + ".ogg"), samples.astype(np.float32), RATE, format="OGG", subtype="VORBIS")

shutil.copy2(BOTTLE, os.path.join(OUT, "bottle_pick.ogg"))
print("wrote", len(sounds) + 1, "files to", OUT)
