#!/usr/bin/env python3
"""Kesar delivery demo sound set: the Antigravity Audio v2 sounds cleaned up and extended, plus the few that were missing.

Reads (never writes) VehicleApproval/KesarVehicles_v1/Audio_v2/WAV/. Writes only beside this script. Standard library only.

    python3 Docs/demo/audio/make_demo_audio.py              # make every file, measure them, write listen.html
    python3 Docs/demo/audio/make_demo_audio.py --no-music   # skip the (slowest) music loop
    python3 Docs/demo/audio/make_demo_audio.py --check      # only measure the files already here

What "improved" means here: trimmed, DC removed, low-end boom high-passed, bright edges shelved down, clean fade-outs,
one loudness target per category (loudest 100 ms RMS for effects, file RMS for loops), varispeed variations for repeated
sounds, and the 6 s v2 ambience loops rebuilt as 32-40 s random-window collages with new event layers so they do not
audibly repeat. Loops: beds are made 1 s longer and equal-power crossfaded tail-into-head; events are added circularly.
Every sound uses its own seeded generator, so retuning one never re-rolls another.
"""
import json, math, os, random, re, struct, sys, wave

RATE = 44100
LOW = 11025                      # beds with nothing above ~3 kHz are made here and upsampled x4
HERE = os.path.dirname(os.path.abspath(__file__))
TAU = 2 * math.pi


# ---------------------------------------------------------------- building blocks
def secs(t, rate=RATE): return int(round(t * rate))

def noise(n, r): u = r.uniform; return [u(-1.0, 1.0) for _ in range(n)]

def lowpass(buf, cut, rate=RATE):
    a = 1 - math.exp(-TAU * cut / rate); y = 0.0; out = [0.0] * len(buf)
    for i, v in enumerate(buf):
        y += a * (v - y); out[i] = y
    return out

def highpass(buf, cut, rate=RATE):
    lp = lowpass(buf, cut, rate)
    return [v - l for v, l in zip(buf, lp)]

def resonator(buf, f, bw, rate=RATE):
    """Two-pole band-pass; unity-ish gain at the centre."""
    r = math.exp(-math.pi * bw / rate); a1 = 2 * r * math.cos(TAU * f / rate); a2 = -r * r; g = 1 - r
    y1 = y2 = 0.0; out = [0.0] * len(buf)
    for i, v in enumerate(buf):
        y = g * v + a1 * y1 + a2 * y2; y2 = y1; y1 = y; out[i] = y
    return out

def upsample4(buf):
    """Linear x4, then a gentle low-pass to remove the interpolation corners."""
    out = []; ext = out.extend; n = len(buf)
    for i in range(n):
        a = buf[i]; b = buf[i + 1] if i + 1 < n else a; d = (b - a) * 0.25
        ext((a, a + d, a + 2 * d, a + 3 * d))
    return lowpass(out, 4000)

def smooth_env(n, step_s, lo, hi, r, rate=RATE):
    """A random curve through a new point every ~step_s seconds, cosine-interpolated: gusts, syllables, swells."""
    step = max(2, secs(step_s, rate)); pts = [r.uniform(lo, hi) for _ in range(n // step + 3)]
    out = [0.0] * n
    for i in range(n):
        k, f = divmod(i, step); x = (1 - math.cos(math.pi * f / step)) * 0.5
        out[i] = pts[k] * (1 - x) + pts[k + 1] * x
    return out

def mul(a, b): return [x * y for x, y in zip(a, b)]
def gain(buf, g): return [v * g for v in buf]

def mix_into(dst, src, at, g=1.0, wrap=True):
    """Add src into dst starting at sample `at`; with wrap the overflow continues at the start (seamless loops)."""
    L = len(dst)
    for i, v in enumerate(src):
        j = at + i
        if j >= L:
            if not wrap: break
            j %= L
        dst[j] += v * g

def loop_bed(bed, L, x):
    """bed has L + x samples; equal-power crossfade its last x into its first x, return exactly L samples."""
    out = bed[:L]
    for i in range(x):
        t = i / x
        out[i] = bed[i] * math.sin(0.5 * math.pi * t) + bed[L + i] * math.cos(0.5 * math.pi * t)
    return out

def decay_env(n, attack_s, tau_s, rate=RATE):
    a = max(1, secs(attack_s, rate)); k = math.exp(-1.0 / max(1, tau_s * rate)); out = [0.0] * n; g = 1.0
    for i in range(n):
        if i < a: out[i] = i / a
        else: out[i] = g; g *= k
    return out

def partials(dur, parts, attack=0.001, phase_r=None):
    """Sum of decaying sines: (freq, amp, tau). Modal synthesis for bells, coins, chimes, wood."""
    n = secs(dur); out = [0.0] * n
    for f, amp, tau in parts:
        if f >= RATE * 0.45: continue
        w = TAU * f / RATE; k = math.exp(-1.0 / (tau * RATE)); a = amp
        ph = phase_r.random() * TAU if phase_r else 0.0
        at = max(1, secs(attack))
        for i in range(n):
            out[i] += a * math.sin(ph + w * i) * (i / at if i < at else 1.0)
            if i >= at: a *= k
            if a < 1e-5: break
    return out

def tail_fade(buf, t=0.02):
    n = min(len(buf), secs(t))
    for i in range(n): buf[-1 - i] *= i / n
    return buf


# ---------------------------------------------------------------- sound sources
def vowel_call(r, syllables, distance_cut=1600):
    """A far, wordless vendor-like call: a glottal saw through three formants, sliding pitch per syllable."""
    VOW = {"a": (750, 1150, 2500), "o": (500, 850, 2400), "e": (480, 1900, 2600), "u": (350, 750, 2300)}
    out = []
    for vow, dur, f0, f1, loud in syllables:
        n = secs(dur); ph = 0.0; src = [0.0] * n
        for i in range(n):
            x = i / n; f = f0 + (f1 - f0) * (x * x * (3 - 2 * x)) + 3.0 * math.sin(TAU * 5.5 * i / RATE)
            ph = (ph + f / RATE) % 1.0; src[i] = 2 * ph - 1 + r.uniform(-0.08, 0.08)
        F = VOW[vow]
        v = [a + 0.5 * b + 0.18 * c for a, b, c in zip(resonator(src, F[0], 90), resonator(src, F[1], 110),
                                                        resonator(src, F[2], 160))]
        att = secs(0.06)
        for i in range(n):
            e = min(1.0, i / att) * min(1.0, (n - i) / att); v[i] *= e * loud
        out.extend(v); out.extend([0.0] * secs(r.uniform(0.03, 0.08)))
    out = lowpass(lowpass(out, distance_cut), distance_cut)
    echo = secs(0.14); res = out + [0.0] * (echo * 3)          # a lane wall or two bounce it back
    for k, g in ((1, 0.28), (2, 0.10)):
        for i, v in enumerate(out): res[i + echo * k] += v * g
    return res

def bike_bell(r):
    """Thumb-lever bell: a few fast strikes of a small inharmonic dome, then the ring."""
    f = r.uniform(2300, 2700)
    one = partials(0.9, [(f, 1.0, 0.25), (f * 1.53, 0.5, 0.16), (f * 2.19, 0.3, 0.09), (f * 2.84, 0.18, 0.06)],
                   phase_r=r)
    n = secs(1.2); out = [0.0] * n
    for k in range(r.choice((2, 3, 4))):
        mix_into(out, one, secs(k * 0.075), 0.8 if k else 1.0, wrap=False)
    return lowpass(out, 5000)

def clatter(r):
    """Steel pots and a tray knocked together somewhere down the lane."""
    n = secs(0.8); out = [0.0] * n
    for k in range(r.randint(2, 4)):
        f = r.uniform(900, 1800)
        hit = partials(0.5, [(f, 1, 0.08), (f * 2.7, 0.5, 0.05), (f * 4.2, 0.3, 0.03), (f * 5.9, 0.2, 0.02)], phase_r=r)
        click = [r.uniform(-1, 1) * math.exp(-i / 60) for i in range(400)]
        mix_into(hit, click, 0, 0.5, wrap=False)
        mix_into(out, hit, secs(k * r.uniform(0.06, 0.16)), r.uniform(0.5, 1.0), wrap=False)
    return lowpass(out, 3500)

def chirp(dur, f_a, f_b, f_c, vib=0.0, vib_rate=30.0, amp=1.0):
    """A bird note: pitch rises a->b then falls b->c, with optional fast warble, sin^2 envelope."""
    n = secs(dur); out = [0.0] * n; ph = 0.0
    for i in range(n):
        x = i / n
        f = f_a + (f_b - f_a) * (x / 0.4) if x < 0.4 else f_b + (f_c - f_b) * ((x - 0.4) / 0.6)
        f += vib * math.sin(TAU * vib_rate * i / RATE)
        ph += TAU * f / RATE; e = math.sin(math.pi * x) ** 2
        out[i] = amp * e * (math.sin(ph) + 0.12 * math.sin(2 * ph))
    return out

def sparrow(r):
    out = []; base = r.uniform(3400, 4200)
    for _ in range(r.randint(3, 7)):
        out += chirp(r.uniform(0.04, 0.07), base * 0.9, base * 1.15, base * 0.8, amp=r.uniform(0.6, 1.0))
        out += [0.0] * secs(r.uniform(0.06, 0.14))
    return out

def myna(r):
    """Varied whistles, clicks and a gurgle: mynas are the loudest birds in an Indian town."""
    out = []
    for _ in range(r.randint(2, 5)):
        kind = r.random()
        if kind < 0.45:
            a = r.uniform(1400, 2200); out += chirp(r.uniform(0.15, 0.3), a, a * r.uniform(1.2, 1.6), a * 0.9, vib=40, vib_rate=7)
        elif kind < 0.75:
            a = r.uniform(1800, 2800); out += chirp(r.uniform(0.08, 0.14), a, a * 1.1, a * 0.6, vib=300, vib_rate=45)
        else:
            a = r.uniform(2500, 3500); out += chirp(0.03, a, a * 1.3, a, amp=0.8)
        out += [0.0] * secs(r.uniform(0.08, 0.3))
    return out

def dog_bark(r):
    out = []
    for _ in range(r.randint(2, 3)):
        n = secs(r.uniform(0.14, 0.2)); ph = 0.0; src = [0.0] * n; f0 = r.uniform(380, 520)
        for i in range(n):
            x = i / n; f = f0 * (1.15 - 0.5 * x); ph = (ph + f / RATE) % 1.0
            src[i] = (2 * ph - 1) * 0.8 + r.uniform(-0.35, 0.35)
        v = [a + 0.6 * b + 0.2 * c for a, b, c in zip(resonator(src, 650, 160), resonator(src, 1250, 200),
                                                       resonator(src, 2500, 300))]
        out += mul(v, decay_env(n, 0.01, 0.07)) + [0.0] * secs(r.uniform(0.25, 0.45))
    out = lowpass(lowpass(out, 1300), 1300)                 # far away: the top end is gone
    echo = secs(0.21); res = out + [0.0] * echo
    for i, v in enumerate(out): res[i + echo] += v * 0.3
    return res

def far_horn(r):
    n = secs(r.uniform(0.25, 0.5)); out = [0.0] * n; p1 = p2 = 0.0; f1 = r.uniform(380, 440); f2 = f1 * 1.26
    for i in range(n):
        p1 = (p1 + f1 / RATE) % 1.0; p2 = (p2 + f2 / RATE) % 1.0
        out[i] = (2 * p1 - 1) + 0.8 * (2 * p2 - 1)
    att = secs(0.02)
    for i in range(n): out[i] *= min(1.0, i / att, (n - i) / att)
    return lowpass(lowpass(out, 1100), 1100)

def temple_bell(r, f=520):
    return partials(6.0, [(f, 1, 1.8), (f * 2.0, 0.5, 1.2), (f * 2.76, 0.35, 0.9), (f * 3.9, 0.2, 0.5),
                          (f * 5.4, 0.12, 0.3), (f * 0.5, 0.3, 2.2)], attack=0.002, phase_r=r)

def bubble(r):
    n = secs(r.uniform(0.012, 0.03)); f0 = r.uniform(500, 1200); out = [0.0] * n; ph = 0.0
    for i in range(n):
        x = i / n; ph += TAU * f0 * (1 + 0.8 * x) / RATE; out[i] = math.sin(ph) * math.exp(-4 * x) * min(1, i / 30)
    return out


# ---------------------------------------------------------------- beds (made at LOW rate)
def murmur(r, n_low, streams=6):
    """A crowd with no words: voiced-and-breathy streams, each with its own pitch, formants and syllable rhythm."""
    out = [0.0] * n_low
    for s in range(streams):
        f0 = r.uniform(105, 230); ph = 0.0; pitch = smooth_env(n_low, 0.35, 0.85, 1.2, r, LOW)
        src = [0.0] * n_low; u = r.uniform
        for i in range(n_low):
            ph = (ph + f0 * pitch[i] / LOW) % 1.0; src[i] = 0.55 * (2 * ph - 1) + 0.45 * u(-1, 1)
        f1 = r.uniform(450, 800); f2 = r.uniform(1100, 1900)
        v = [a + 0.5 * b for a, b in zip(resonator(src, f1, 260, LOW), resonator(src, f2, 380, LOW))]
        syll = smooth_env(n_low, r.uniform(0.12, 0.22), 0.0, 1.0, r, LOW)
        talk = smooth_env(n_low, r.uniform(2.0, 4.0), 0.0, 1.0, r, LOW)  # people talk, then pause
        for i in range(n_low):
            t = talk[i]; out[i] += v[i] * syll[i] * syll[i] * (t * t if t > 0.25 else 0.0)
    return lowpass(out, 1800, LOW)

def traffic_hum(r, n_low):
    b = noise(n_low, r); y = 0.0
    for i in range(n_low): y = 0.995 * y + 0.05 * b[i]; b[i] = y        # brown
    body = lowpass(b, 180, LOW); swell = smooth_env(n_low, 3.0, 0.5, 1.0, r, LOW)
    return mul(highpass(body, 35, LOW), swell)

def wind(r, n_low, lo=250, hi=1100, gust=1.6):
    w = highpass(lowpass(noise(n_low, r), hi, LOW), lo, LOW)
    g = smooth_env(n_low, gust, 0.15, 1.0, r, LOW)
    return [v * e * e for v, e in zip(w, g)]

def rms(buf): return math.sqrt(sum(v * v for v in buf) / max(1, len(buf)))


# ---------------------------------------------------------------- Audio v2 sources (read only, never written)
V2 = os.path.normpath(os.path.join(HERE, "..", "..", "..", "VehicleApproval", "KesarVehicles_v1", "Audio_v2", "WAV"))
A1 = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Audio"))
MANIFEST = []          # (out name, kind, sources, process, licence) filled as files are made

def read(path):
    with wave.open(path, "rb") as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2 and w.getframerate() == RATE, path
        raw = w.readframes(w.getnframes())
    return [v / 32768 for v in struct.unpack("<%dh" % (len(raw) // 2), raw)]

def v2(rel): return read(os.path.join(V2, rel + ".wav"))

def hp2(buf, cut):  return highpass(highpass(buf, cut), cut)          # 12 dB/oct: removes boom and handling rumble
def lp2(buf, cut):  return lowpass(lowpass(buf, cut), cut)

def deharsh(buf, cut=7000, amount=0.5):
    """Gentle high shelf down: keeps the air, takes the edge off a bright transient."""
    lp = lowpass(buf, cut)
    return [l + (v - l) * (1 - amount) for v, l in zip(buf, lp)]

def remove_dc(buf):
    m = sum(buf) / max(1, len(buf)); return [v - m for v in buf]

def trim(buf, thresh=0.003, pre_ms=2):
    """Drop leading silence (keep pre_ms before the first transient) and trailing silence."""
    pk = max(abs(v) for v in buf) or 1; t = thresh * pk
    a = next((i for i, v in enumerate(buf) if abs(v) > t), 0); a = max(0, a - secs(pre_ms / 1000))
    b = len(buf) - next((i for i, v in enumerate(reversed(buf)) if abs(v) > t * 0.5), 0)
    return buf[a:max(a + 1, b)]

def fade_out(buf, t=0.03):
    """Equal-power-ish tail so a clip never stops on a non-zero sample (several v2 UI clips end at -57 dB, not silence)."""
    n = min(len(buf), secs(t))
    for i in range(n): buf[-1 - i] *= math.sin(0.5 * math.pi * i / n)
    return buf

def fade_in(buf, t=0.001):
    n = min(len(buf), max(1, secs(t)))
    for i in range(n): buf[i] *= i / n
    return buf

def resample(buf, ratio):
    """Linear-interpolation varispeed: ratio > 1 = higher and shorter. Used for small (+-6 %) variations."""
    n = int(len(buf) / ratio); out = [0.0] * n; L = len(buf) - 1
    for i in range(n):
        x = i * ratio; k = int(x); f = x - k
        out[i] = buf[k] * (1 - f) + buf[min(k + 1, L)] * f
    return out

def loudest(buf, win_s=0.1):
    """RMS of the loudest window: the loudness a player hears from a short effect."""
    w = max(1, min(len(buf), secs(win_s))); best = 0.0; acc = sum(v * v for v in buf[:w])
    best = acc
    for i in range(w, len(buf)):
        acc += buf[i] * buf[i] - buf[i - w] * buf[i - w]
        if acc > best: best = acc
    return math.sqrt(max(best, 0) / w)

def clean_shot(buf, lo=60, harsh=None, tail=0.03):
    b = remove_dc(trim(buf)); b = hp2(b, lo)
    if harsh: b = deharsh(b, *harsh)
    return fade_out(fade_in(b), tail)

def collage(src, n, r, seg=(2.5, 5.0), xf=0.4):
    """Make n samples from a short circular loop: random windows at random offsets, equal-power crossfaded, with a slow
    level drift. A 6 s loop tiled sounds like a 6 s loop; this does not repeat a window in any obvious order."""
    S = len(src); X = secs(xf); out = [0.0] * n; pos = 0; first = True
    while pos < n:
        ln = secs(r.uniform(*seg)) + X; off = r.randrange(S); g = r.uniform(0.8, 1.1)
        for i in range(ln):
            j = pos + i
            if j >= n: break
            v = src[(off + i) % S] * g
            if not first and i < X: v *= math.sin(0.5 * math.pi * i / X)
            if i >= ln - X: v *= math.cos(0.5 * math.pi * (i - (ln - X)) / X)
            out[j] += v
        pos += ln - X; first = False
    return out

def norm_rms(buf): r_ = rms(buf) or 1; return [v / r_ for v in buf]


# ---------------------------------------------------------------- the ambiences (v2 beds + new event layers)
def scatter(r, L, count): return sorted(r.randrange(L) for _ in range(count))

def amb_bazaar(L_s=40):
    r = random.Random(101); L = secs(L_s); X = secs(1.0); N = L + X; nl = N // 4 + 2
    city = norm_rms(hp2(collage(v2("Ambience/city_traffic"), N, r), 140))      # CC0 164213, morning city
    crowd = norm_rms(upsample4(murmur(r, nl, streams=5))[:N])                    # wordless crowd, synthetic
    out = loop_bed([c * 0.08 + m * 0.14 for c, m in zip(city, crowd)], L, X)
    for at in scatter(r, L, 6):                                                  # far vendor-like calls, no words
        sy = [(r.choice("aoe"), r.uniform(0.25, 0.45), r.uniform(230, 300), r.uniform(280, 360), 1.0)
              for _ in range(r.randint(1, 2))]
        sy.append((r.choice("aou"), r.uniform(0.6, 1.0), r.uniform(300, 360), r.uniform(200, 250), 0.9))
        call = vowel_call(r, sy); mix_into(out, call, at, r.uniform(0.035, 0.06) / (rms(call) or 1) * 0.6)
    for at in scatter(r, L, 5): mix_into(out, bike_bell(r), at, r.uniform(0.02, 0.04))
    for at in scatter(r, L, 7): mix_into(out, clatter(r), at, r.uniform(0.015, 0.03))
    for at in scatter(r, L, 2): mix_into(out, far_horn(r), at, 0.025)
    for at in scatter(r, L, 4): mix_into(out, sparrow(r), at, 0.01)
    MANIFEST.append(("amb_bazaar", "loop", "Audio_v2 Ambience/city_traffic (Freesound 164213)",
                     "6 s loop rebuilt as a 40 s random-window collage, 140 Hz high-pass (the v2 bed was 41 % below 150 Hz); added synthetic wordless crowd, "
                     "far sung vendor-like calls, bicycle bells, steel-pot clatter, a far horn, sparrows; 1 s crossfade loop",
                     "CC0 (verified 2026-12-22) + own synthesis"))
    return out

def amb_street(L_s=40):
    r = random.Random(202); L = secs(L_s); X = secs(1.0); N = L + X
    city = norm_rms(lp2(hp2(collage(v2("Ambience/city_traffic"), N, r), 140), 2500))   # further away: top end gone
    wnd = norm_rms(hp2(collage(v2("Ambience/desert_wind"), N, r, seg=(3, 6), xf=0.6), 120))
    out = loop_bed([c * 0.06 + w * 0.035 for c, w in zip(city, wnd)], L, X)
    for at in scatter(r, L, 9): mix_into(out, sparrow(r), at, r.uniform(0.018, 0.035))
    for at in scatter(r, L, 6): mix_into(out, myna(r), at, r.uniform(0.022, 0.04))
    for at in scatter(r, L, 2): mix_into(out, dog_bark(r), at, 0.045)
    for at in scatter(r, L, 1): mix_into(out, far_horn(r), at, 0.018)
    for at in scatter(r, L, 1): mix_into(out, bike_bell(r), at, 0.013)
    MANIFEST.append(("amb_street", "loop", "Audio_v2 Ambience/city_traffic (164213) + Ambience/desert_wind (645305)",
                     "both rebuilt as 40 s collages; city 140 Hz high-pass and low-passed to 2.5 kHz (distant), wind high-passed 120 Hz; "
                     "added synthetic sparrows, mynas, a far dog, one far horn and bell; 1 s crossfade loop",
                     "CC0 (verified 2026-12-22) + own synthesis"))
    return out

def amb_indoor(L_s=32):
    r = random.Random(303); L = secs(L_s); X = secs(1.0); N = L + X
    room = norm_rms(lp2(hp2(collage(v2("Ambience/interior"), N, r), 70), 1800))       # street heard through a wall
    blade = 144.0 / L_s; air = norm_rms(lp2(noise(N, r), 700)); fan = [0.0] * N
    for i in range(N):                                                               # ceiling fan, synthetic
        t = i / RATE; m = 0.55 + 0.45 * math.sin(TAU * blade * t); m *= m
        fan[i] = air[i] * 0.045 * (0.4 + m) + 0.008 * math.sin(TAU * 100 * t) + 0.003 * math.sin(TAU * 200 * t)
    out = loop_bed([f + q * 0.05 for f, q in zip(fan, room)], L, X)
    for at in scatter(r, L, 2): mix_into(out, lowpass(far_horn(r), 500), at, 0.025)
    for at in scatter(r, L, 3): mix_into(out, lowpass(sparrow(r), 2500), at, 0.005)
    MANIFEST.append(("amb_indoor", "loop", "Audio_v2 Ambience/interior (Freesound 164213)",
                     "rebuilt as a 32 s collage, 70 Hz high-pass, 1.8 kHz low-pass (street through a wall); added a "
                     "synthetic ceiling fan (blade swish 4.5/s, 100 Hz motor hum), muffled horn and birds; 1 s crossfade",
                     "CC0 (verified 2026-12-22) + own synthesis"))
    return out

def amb_ghat(L_s=32):
    r = random.Random(404); L = secs(L_s); X = secs(1.0); N = L + X; nl = N // 4 + 2
    water = [0.0] * nl
    for lo, hi, step, g in ((80, 300, 1.6, 1.0), (300, 900, 0.9, 0.7), (900, 2400, 0.45, 0.35)):
        band = norm_rms(highpass(lowpass(noise(nl, r), hi, LOW), lo, LOW))
        sw = smooth_env(nl, step, 0.05, 1.0, r, LOW)
        for i in range(nl): water[i] += band[i] * g * sw[i] * sw[i]
    water = norm_rms(upsample4(water)[:N])
    wnd = norm_rms(hp2(collage(v2("Ambience/desert_wind"), N, r, seg=(3, 6), xf=0.6), 120))
    out = loop_bed([w * 0.08 + d * 0.035 for w, d in zip(water, wnd)], L, X)
    for at in scatter(r, L, 140): mix_into(out, bubble(r), at, r.uniform(0.01, 0.03))
    for at in scatter(r, L, 2): mix_into(out, temple_bell(r, r.choice((480, 520))), at, 0.045)
    for at in scatter(r, L, 4): mix_into(out, myna(r), at, 0.018)
    MANIFEST.append(("amb_ghat", "loop", "Audio_v2 Ambience/desert_wind (Freesound 645305); water is new",
                     "v2 has no river: lapping water synthesised in three bands with their own swells, small bubbles; "
                     "v2 wind as a 32 s collage under it; a far temple bell twice, mynas; 1 s crossfade loop",
                     "CC0 (verified 2026-12-22) + own synthesis"))
    return out


# ---------------------------------------------------------------- one-shots (improved v2 + new where missing)
def soft_note(f, dur, level=1.0, tau=None, attack=0.004):
    tau = tau or dur / 4
    return gain(partials(dur, [(f, 1, tau), (f * 2, 0.25, tau * 0.6), (f * 4, 0.08, tau * 0.25)], attack=attack), level)

def coin(r, f=None):
    f = f or r.uniform(3800, 5200)
    return partials(0.35, [(f, 1, 0.09), (f * 1.41, 0.7, 0.07), (f * 1.83, 0.5, 0.05), (f * 2.62, 0.3, 0.03),
                           (f * 0.61, 0.4, 0.06)], phase_r=r)

def place(n_s, *layers):
    out = [0.0] * secs(n_s)
    for buf, at, g in layers: mix_into(out, buf, secs(at), g, wrap=False)
    return out

SHOT_TARGET = {"step": -24.0, "door": -19.0, "ui": -24.0, "reward": -19.0, "parcel": -21.0}   # loudest-100 ms RMS, dBFS

def one_shots():
    r = random.Random(505); S = {}
    def add(name, buf, cat, src, proc, lic):
        S[name] = (buf, cat); MANIFEST.append((name, cat, src, proc, lic))
    CC0 = "CC0 (verified 2026-12-22)"
    # footsteps: originals cleaned + varispeed variants (6 concrete/stone, 6 dirt lane, 4 wood floor)
    for kind, rel, srcid, count in (("stone", "Movement/footstep_0%d", "459964", 4),
                                    ("dirt", "Movement/footstep_gravel_0%d", "505831", 4),
                                    ("wood", "Movement/footstep_wood_0%d", "459970", 4)):
        base = [clean_shot(v2(rel % (k + 1)), lo=90, harsh=(6500, 0.35)) for k in range(count)]
        for k, b in enumerate(base):
            add("step_%s_%02d" % (kind, k + 1), b, "step", "Audio_v2 " + rel % (k + 1) + " (Freesound %s)" % srcid,
                "trimmed, DC removed, 90 Hz 12 dB/oct high-pass (was %s low-end boom), soft shelf above 6.5 kHz, "
                "fade-out, loudness matched" % "25-47 %", CC0 + " (hybrid: v2 adds a synthetic layer)")
        if kind != "wood":
            for k, ratio in enumerate((0.95, 1.05)):
                add("step_%s_%02d" % (kind, count + k + 1), fade_out(resample(base[k + 1], ratio)), "step",
                    "Audio_v2 " + rel % (k + 2) + " (Freesound %s)" % srcid,
                    "variant: cleaned as above, varispeed x%.2f" % ratio, CC0)
    # doors: v2 open/close cleaned, plus a lower and a higher variant of each
    for nm in ("door_open", "door_close"):
        b = clean_shot(v2("Surfaces/" + nm), lo=70, harsh=(6000, 0.3), tail=0.05)
        add(nm, b, "door", "Audio_v2 Surfaces/%s (Freesound 406635)" % nm,
            "trimmed, 70 Hz high-pass, soft shelf above 6 kHz, 50 ms fade-out, loudness matched", CC0)
        for k, ratio in enumerate((0.93, 1.06)):
            add("%s_%02d" % (nm, k + 2), fade_out(resample(b, ratio), 0.05), "door",
                "Audio_v2 Surfaces/%s (406635)" % nm, "variant: varispeed x%.2f" % ratio, CC0)
    # door knock: three raps built from the v2 wood impacts (window knocks 388395 + hollow wood 459970)
    raps = [lp2(clean_shot(v2("Surfaces/impact_wood" + s), lo=110), 3200) for s in ("", "_1", "_2")]
    add("door_knock", fade_out(place(0.9, (raps[0], 0, 1.0), (raps[1], 0.19, 0.95), (raps[2], 0.36, 0.8)), 0.08), "door",
        "Audio_v2 Surfaces/impact_wood, _1, _2 (388395, 459970)",
        "three raps 0.19 s apart from the three wood impacts, 110 Hz high-pass, 3.2 kHz low-pass (knuckle on a "
        "wooden door, not a bat)", CC0)
    # parcel: cloth/cardboard handling from v2 crouch (320876) + a soft thump + a quiet two-note "got it" (new)
    rustle = clean_shot(v2("Movement/crouch"), lo=300)[:secs(0.28)]
    thump = lp2(clean_shot(v2("Surfaces/impact_plastic"), lo=90), 1200)
    add("parcel_pickup", fade_out(place(0.6, (fade_out(rustle, 0.08), 0, 0.7), (thump, 0.03, 0.8),
                                        (soft_note(784, 0.25), 0.14, 0.18), (soft_note(1175, 0.3), 0.22, 0.2)), 0.06),
        "parcel", "Audio_v2 Movement/crouch (320876), Surfaces/impact_plastic (388395, 260078) + new notes",
        "handling rustle (300 Hz high-pass, first 0.28 s) and a low-passed box thump, then a quiet rising "
        "two-note cue (synthesised)", CC0 + " + own synthesis")
    box = lp2(clean_shot(v2("Surfaces/impact_wood_1"), lo=80), 800)
    add("parcel_deliver", fade_out(place(1.0, (box, 0, 1.0), (fade_out(rustle[:secs(0.15)], 0.05), 0.01, 0.3),
                                         (soft_note(587, 0.45), 0.15, 0.22), (soft_note(740, 0.45), 0.25, 0.22),
                                         (soft_note(880, 0.5), 0.35, 0.24)), 0.08),
        "parcel", "Audio_v2 Surfaces/impact_wood_1 (388395, 459970), Movement/crouch (320876) + new notes",
        "box set down on a step (wood impact low-passed to 800 Hz) and a friendly rising three notes (synthesised)",
        CC0 + " + own synthesis")
    # payment and chai
    vcoin = clean_shot(v2("Interface/coin"), lo=200, harsh=(8000, 0.3), tail=0.06)
    clinks = [(coin(r), 0.0 + k * r.uniform(0.03, 0.06), r.uniform(0.2, 0.4)) for k in range(6)]
    add("pay_coins", fade_out(place(1.0, *clinks, (vcoin, 0.28, 1.0)), 0.08), "reward",
        "Audio_v2 Interface/coin (Freesound 492020, hybrid) + new coin clinks",
        "v2 coin cue cleaned (200 Hz high-pass, shelf above 8 kHz, clean tail) after six synthesised coins landing "
        "in a palm", CC0 + " + own synthesis")
    vbuy = clean_shot(v2("Interface/purchase"), lo=150, harsh=(8000, 0.3), tail=0.06)
    f = 2150
    cup = partials(0.5, [(f, 1, 0.07), (f * 2.32, 0.5, 0.05), (f * 3.7, 0.25, 0.03), (f * 0.48, 0.3, 0.05)], phase_r=r)
    add("chai_buy", fade_out(place(1.0, (vbuy, 0, 0.9), (cup, 0.42, 0.45), (lp2(cup, 1500), 0.47, 0.2)), 0.08),
        "reward", "Audio_v2 Interface/purchase (Freesound 492020, hybrid) + new cup",
        "v2 purchase cleaned, then a small clay/glass cup set down on a counter (synthesised modal clink)",
        CC0 + " + own synthesis")
    # jobs
    add("job_new", clean_shot(v2("Interface/mission_start"), lo=150, harsh=(8000, 0.3), tail=0.08), "reward",
        "Audio_v2 Interface/mission_start (492020, hybrid)", "150 Hz high-pass, shelf above 8 kHz, clean 80 ms tail, "
        "loudness matched", CC0)
    add("job_complete", clean_shot(v2("Interface/achievement"), lo=120, harsh=(8000, 0.3), tail=0.15), "reward",
        "Audio_v2 Interface/achievement (492020, hybrid)", "120 Hz high-pass, shelf above 8 kHz, clean 150 ms tail, "
        "loudness matched", CC0)
    # menu
    for nm, rel in (("menu_move", "ui_hover"), ("menu_select", "ui_click"), ("menu_back", "ui_back")):
        add(nm, clean_shot(v2("Interface/" + rel), lo=200, harsh=(8000, 0.3), tail=0.02 if nm == "menu_move" else 0.05),
            "ui", "Audio_v2 Interface/%s (Freesound 260078, hybrid)" % rel,
            "200 Hz high-pass, shelf above 8 kHz, clean tail (the v2 clip stopped at -57 dB, not silence), "
            "loudness matched", CC0)
    return S


# ---------------------------------------------------------------- music (Raag Bhupali flavour: drone + bowed voice)
SA = 146.83                                                     # D3
RATIO = {"S": 1, "R": 9 / 8, "G": 5 / 4, "P": 3 / 2, "D": 5 / 3}

def ks_string(f, dur, r, loss=0.996, bright=0.5):
    """Karplus-Strong with an all-pass for exact tuning; `bright` mixes in a little buzz (tanpura jawari)."""
    n = secs(dur); d = RATE / f - 0.5; N = int(d); frac = d - N; C = (1 - frac) / (1 + frac)
    buf = lowpass(noise(N, r), 2000 + 6000 * bright); out = [0.0] * n; idx = 0; prev = 0.0; ap_x = ap_y = 0.0
    for i in range(n):
        cur = buf[idx]; nxt = buf[(idx + 1) % N]
        avg = loss * 0.5 * (cur + nxt)
        y = C * avg + ap_x - C * ap_y; ap_x = avg; ap_y = y
        out[i] = cur; buf[idx] = y; idx = (idx + 1) % N
    for i in range(n):                                          # soft buzz: a touch of rectification
        v = out[i]; out[i] = v + bright * 0.25 * abs(v)
    return highpass(out, 40)

def wavetable(harm=10, size=2048):
    return [sum(math.sin(TAU * k * i / size) / k ** 1.3 * (0.6 if k % 2 == 0 else 1.0) for k in range(1, harm + 1))
            for i in range(size)]

def music_demo(L_s=64):
    r = random.Random(606); L = secs(L_s); out = [0.0] * L
    # tanpura: Pa Sa' Sa' Sa (low), one pluck a second (offset 0.5 s so the loop seam is not a pluck onset), a 4 s cycle rendered circularly then tiled (exact steady state)
    cyc = secs(4.0); tan = [0.0] * cyc
    for k, f in enumerate((SA * 0.75, SA, SA, SA * 0.5)):
        mix_into(tan, ks_string(f, 5.5, r, loss=0.9985, bright=0.6), secs(k * 1.0 + 0.5), 0.5 if k < 3 else 0.6)
    for i in range(L): out[i] += tan[i % cyc]
    # shruti-box pad on Sa and Pa, frequencies nudged to whole cycles in the loop
    for f, a in ((SA * 0.5, 0.05), (SA * 0.75, 0.03), (SA, 0.025)):
        fq = round(f * L_s) / L_s; w = TAU * fq / RATE
        for i in range(L): out[i] += a * math.sin(w * i) * (0.85 + 0.15 * math.sin(TAU * i / L * 4))
    # melody: bowed voice an octave up, with meend (glide into each note) and late vibrato. Beats = 1 s.
    S, R, G, P, D = (RATIO[k] * SA * 2 for k in "SRGPD")
    lo_D, lo_P, hiS, hiR = D / 2, P / 2, S * 2, R * 2
    phrase = [("r", 2), (G, 2), (R, 1), (S, 1), (R, 1), (G, 1), (P, 2), (G, 1), (R, 1), (S, 3), ("r", 2),
              (lo_D, 1), (S, 1), (R, 1), (G, 2), (P, 1), (D, 2), (P, 1), (G, 1), (P, 3), ("r", 2),
              (D, 1), (hiS, 2), (D, 1), (P, 1), (G, 2), (R, 1), (G, 1), (P, 2), (G, 1), (R, 1), (S, 2), ("r", 2),
              (lo_P, 1), (lo_D, 1), (S, 2), (R, 1), (G, 1), (R, 1), (S, 4), ("r", 3)]
    total = sum(b for _, b in phrase); assert total <= L_s, total
    phrase[-1] = ("r", phrase[-1][1] + (L_s - total))
    table = wavetable(); T = len(table)
    voice = [0.0] * L; t = 0; prev_f = None; ph = 0.0
    for note, beats in phrase:
        n = secs(beats)
        if note == "r":
            t += n; prev_f = None; continue
        f = note; start_f = prev_f if prev_f else f * 0.97; glide = secs(0.18 if prev_f else 0.08)
        att = secs(0.09); rel = secs(0.22)
        for i in range(n + rel):
            j = t + i
            if j >= L: break
            ff = start_f + (f - start_f) * min(1.0, i / glide) ** 0.6
            if i > secs(0.45): ff *= 1 + 0.006 * math.sin(TAU * 5.2 * (i - secs(0.45)) / RATE) * min(1.0, (i - secs(0.45)) / secs(0.4))
            ph = (ph + ff * T / RATE) % T
            k = int(ph); x = ph - k; v = table[k] * (1 - x) + table[(k + 1) % T] * x
            e = min(1.0, i / att) * (1.0 if i < n else max(0.0, 1 - (i - n) / rel)) * (1 - 0.12 * i / (n + rel))
            voice[j] += v * e
        t += n; prev_f = f
    body = [a + 0.6 * b + 0.25 * c for a, b, c in zip(resonator(voice, 850, 500), resonator(voice, 1700, 700),
                                                      resonator(voice, 3000, 900))]
    body = lowpass(body, 3800); bn = math.sqrt(sum(v * v for v in body) / L) or 1
    o_r = math.sqrt(sum(v * v for v in out) / L) or 1
    out = [o / o_r * 0.09 + b / bn * 0.11 for o, b in zip(out, body)]
    # a soft room: two early echoes, wrapped (the loop's end flows into its start)
    rev = out[:]
    for dly, g in ((0.11, 0.18), (0.23, 0.1), (0.37, 0.05)):
        mix_into(rev, out, secs(dly), g)
    return rev


# ---------------------------------------------------------------- writing, checks, listening page
def db(x): return max(-120.0, 20 * math.log10(x)) if x > 0 else -120.0

def write(name, buf, peak_db, rms_db=None, loud_db=None):
    """Scale to a loudness target (whole-file RMS for loops, loudest-100 ms RMS for shots), never past the peak ceiling."""
    pk = max(abs(v) for v in buf) or 1.0; g = 10 ** (peak_db / 20) / pk
    if rms_db is not None: g = min(g, 10 ** (rms_db / 20) / (rms(buf) or 1))
    if loud_db is not None: g = min(g, 10 ** (loud_db / 20) / (loudest(buf) or 1))
    with wave.open(os.path.join(HERE, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(round(max(-1.0, min(1.0, v * g)) * 32767))) for v in buf))
    print("wrote", name + ".wav", flush=True)

def goertzel(frame, f):
    w = TAU * f / RATE; c = 2 * math.cos(w); s1 = s2 = 0.0
    for v in frame: s0 = v + c * s1 - s2; s2 = s1; s1 = s0
    return s1 * s1 + s2 * s2 - c * s1 * s2

LOOPS = ("amb_bazaar", "amb_street", "amb_indoor", "amb_ghat", "music_demo")
FREQS = [60 * (12000 / 60) ** (k / 23) for k in range(24)]

def measure(path):
    s = read(path); n = len(s); pk = max(abs(v) for v in s); r_ = rms(s)
    clip = sum(1 for v in s if abs(v) >= 32767 / 32768)
    # seam test: how far the first sample is from where the last two predict it, against the same prediction error
    # everywhere else in the file (1.0 = the join is as smooth as an average sample; a click reads 20+)
    idx = range(2, n, 7); curv = sum(abs(s[i] - 2 * s[i - 1] + s[i - 2]) for i in idx) / max(1, len(idx))
    name = os.path.basename(path)[:-4]
    loop = abs(s[0] - 2 * s[-1] + s[-2]) / (curv or 1) if name in LOOPS else None
    hann = [0.5 - 0.5 * math.cos(TAU * i / 1023) for i in range(1024)]
    frames = 12 if n > 1024 * 12 else max(1, n // 1024); pw = [0.0] * len(FREQS)
    for k in range(frames):
        st = int(k * (n - 1024) / max(1, frames - 1)) if n > 1024 else 0
        fr = [a * b for a, b in zip(s[st:st + 1024], hann)]
        for j, fq in enumerate(FREQS): pw[j] += goertzel(fr, fq)
    tot = sum(pw) or 1
    bands = [sum(p for fq, p in zip(FREQS, pw) if a <= fq < b) / tot * 100
             for a, b in ((0, 250), (250, 1000), (1000, 4000), (4000, 1e9))]
    win = secs(0.05); lv = sorted(db(rms(s[i:i + win])) for i in range(0, max(1, n - win), win))
    return dict(name=name, secs=n / RATE, peak=db(pk), rms=db(r_), loud=db(loudest(s)), clip=clip, loop=loop,
                centroid=sum(fq * p for fq, p in zip(FREQS, pw)) / tot,
                top=[int(FREQS[j]) for j in sorted(range(len(FREQS)), key=lambda j: -pw[j])[:3]], bands=bands,
                flat=math.exp(sum(math.log(p + 1e-20) for p in pw) / len(pw)) / (tot / len(pw)),
                dyn=lv[int(len(lv) * 0.95)] - lv[int(len(lv) * 0.05)] if lv else 0.0, bytes=os.path.getsize(path))

def check():
    files = sorted(f for f in os.listdir(HERE) if f.endswith(".wav")); rows = [measure(os.path.join(HERE, f)) for f in files]
    print("\n%-18s %6s %7s %6s %7s %4s %6s %8s  %-15s %-22s %5s %5s" % ("file", "len_s", "peak", "rms", "loud100",
          "clip", "loop", "centr_Hz", "top_Hz", "bands% <250/1k/4k/>4k", "flat", "dyn"))
    for m in rows:
        print("%-18s %6.2f %7.2f %6.1f %7.1f %4d %6s %8.0f  %-15s %5.1f/%4.1f/%4.1f/%4.1f    %5.3f %5.1f" % (
            m["name"], m["secs"], m["peak"], m["rms"], m["loud"], m["clip"],
            "%.2f" % m["loop"] if m["loop"] is not None else "-", m["centroid"], ",".join(map(str, m["top"])),
            *m["bands"], m["flat"], m["dyn"]))
    total = sum(m["bytes"] for m in rows)
    print("\ntotal size: %.2f MB in %d files" % (total / 1048576, len(rows)))
    print("loop = seam prediction error / mean prediction error (about 1 = as smooth as any sample; a click reads 20+). loud100 = loudest 100 ms RMS. flat = spectral "
          "flatness (white noise ~1, tones low). dyn = 5th-95th percentile spread of 50 ms levels, dB.")
    with open(os.path.join(HERE, "measurements.json"), "w") as fh: json.dump(rows, fh, indent=1)
    return rows

def listen_page(rows):
    """listen.html: original Audio v2 file and the improved one side by side; new-only sounds after them."""
    man = {}
    if os.path.exists(os.path.join(HERE, "manifest.json")):
        man = {m["name"]: m for m in json.load(open(os.path.join(HERE, "manifest.json")))}
    meas = {m["name"]: m for m in rows}
    def before_paths(src):
        out = []
        for cat, nm, tails in re.findall(r"\b(Ambience|Movement|Surfaces|Interface)/(\w+)((?:, _\d)*)", src):
            out.append(cat + "/" + nm)
            for t in re.findall(r"_\d", tails): out.append(cat + "/" + nm + t)
        return [o for o in out if os.path.exists(os.path.join(V2, o + ".wav"))]
    h = ['<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Kesar demo audio: before and after</title>',
         '<style>body{font:15px/1.45 system-ui,sans-serif;background:#1b1b1b;color:#ddd;margin:24px;max-width:1200px}'
         'h1{color:#f0b040;font-weight:600}table{border-collapse:collapse;width:100%}td,th{border-bottom:1px solid #333;'
         'padding:6px 8px;vertical-align:top;text-align:left}th{color:#f0b040}audio{width:260px;height:32px}'
         '.s{color:#999;font-size:13px}</style></head><body><h1>Kesar demo audio: before and after</h1>',
         '<p class="s">Before = the original Antigravity Audio v2 file (untouched, in VehicleApproval/KesarVehicles_v1/'
         'Audio_v2/WAV). After = the improved demo file in this folder. Open this page from the repository checkout so the '
         'relative paths resolve. Loops: enable the loop button in your browser player or listen to the end-to-start join.'
         '</p><table><tr><th>Demo sound</th><th>Before (Audio v2)</th><th>After (demo)</th><th>What changed</th></tr>']
    names = [m["name"] for m in rows]
    for nm in names:
        if nm not in man: continue
        m = man[nm]; ms = meas[nm]; b = before_paths(m["source"])
        before = "".join('<div><audio controls preload="none" src="../../../VehicleApproval/KesarVehicles_v1/Audio_v2/'
                         'WAV/%s.wav"></audio><div class="s">%s</div></div>' % (p, p) for p in b) or '<span class="s">new</span>'
        h.append('<tr><td><b>%s</b><div class="s">%.2f s, peak %.1f dBFS, RMS %.1f dBFS</div></td><td>%s</td><td><audio '
                 'controls preload="none"%s src="%s.wav"></audio></td><td class="s">%s<br>Licence: %s</td></tr>' % (
                     nm, ms["secs"], ms["peak"], ms["rms"], before, " loop" if nm in LOOPS else "", nm, m["process"],
                     m["licence"]))
    h.append("</table></body></html>")
    open(os.path.join(HERE, "listen.html"), "w").write("\n".join(h))
    print("wrote listen.html")


def main():
    if "--check" not in sys.argv:
        write("amb_bazaar", amb_bazaar(), -4.0, rms_db=-28.0)
        write("amb_street", amb_street(), -4.0, rms_db=-31.0)
        write("amb_indoor", amb_indoor(), -4.0, rms_db=-33.0)
        write("amb_ghat", amb_ghat(), -4.0, rms_db=-30.0)
        for name, (buf, cat) in one_shots().items():
            write(name, buf, -1.5, loud_db=SHOT_TARGET[cat])
        if "--no-music" not in sys.argv:
            write("music_demo", music_demo(), -3.0, rms_db=-21.0)
            MANIFEST.append(("music_demo", "loop", "new (no v2 music exists; Assets/Audio/Music/menu_loop.wav is a Western "
                             "minor sine pad)", "64 s loop: tanpura-like Karplus-Strong drone (Pa Sa Sa Sa) and a bowed "
                             "synthetic voice playing a Raag Bhupali-flavoured melody with glides; events wrap so the end "
                             "flows into the start", "own synthesis"))
        with open(os.path.join(HERE, "manifest.json"), "w") as fh:
            json.dump([dict(name=a, kind=b, source=c, process=d, licence=e) for a, b, c, d, e in MANIFEST], fh, indent=1)
    rows = check()
    listen_page(rows)

if __name__ == "__main__":
    main()
