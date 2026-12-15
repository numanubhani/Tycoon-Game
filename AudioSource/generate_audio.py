"""
Business Empire - procedural sound effects and music.
Everything is synthesised here (no downloaded or licensed audio).
Run:  python3 generate_audio.py <output folder>
Writes 22.05 kHz mono 16-bit WAV files (small and cheap on phones).
"""
import sys, os, wave
import numpy as np

SR = 22050
rng = np.random.default_rng(7)
OUT = sys.argv[1] if len(sys.argv) > 1 else "out"


def t(sec):
    return np.arange(int(SR * sec)) / SR


def env(n, attack=0.005, decay=None, total=None):
    """Fast attack, exponential decay envelope."""
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-4), 0, 1)
    d = np.exp(-x / decay) if decay else np.ones(n)
    return a * d


def fade(sig, fin=0.003, fout=0.01):
    n = len(sig)
    i, o = int(SR * fin), int(SR * fout)
    if i: sig[:i] *= np.linspace(0, 1, i)
    if o: sig[-o:] *= np.linspace(1, 0, o)
    return sig


def lowpass(sig, cutoff):
    """One-pole low-pass, run twice for a softer slope."""
    a = np.exp(-2 * np.pi * cutoff / SR)
    for _ in range(2):
        y = np.empty_like(sig)
        prev = 0.0
        b = 1 - a
        for k in range(len(sig)):
            prev = b * sig[k] + a * prev
            y[k] = prev
        sig = y
    return sig


def fast_lowpass(sig, cutoff):
    """FFT brick-ish low-pass with a soft knee (fast for long signals)."""
    spec = np.fft.rfft(sig)
    f = np.fft.rfftfreq(len(sig), 1 / SR)
    spec *= 1 / (1 + (f / cutoff) ** 4)
    return np.fft.irfft(spec, len(sig))


def bandpass(sig, lo, hi):
    spec = np.fft.rfft(sig)
    f = np.fft.rfftfreq(len(sig), 1 / SR)
    spec *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(spec, len(sig))


def bell(freq, sec, decay, partials=((1, 1), (2.76, 0.4), (5.4, 0.2), (8.9, 0.08))):
    x = t(sec)
    s = sum(a * np.sin(2 * np.pi * freq * r * x) * np.exp(-x / (decay / (1 + r * 0.3))) for r, a in partials)
    return s * env(len(x), 0.002)


def tone(freq, sec, decay=None, harm=((1, 1),)):
    x = t(sec)
    s = sum(a * np.sin(2 * np.pi * freq * h * x) for h, a in harm)
    return s * env(len(x), 0.004, decay)


def place(buf, sig, at):
    i = int(at * SR)
    j = min(len(buf), i + len(sig))
    buf[i:j] += sig[: j - i]


def write(name, sig, peak_db=-3.0):
    sig = np.asarray(sig, dtype=np.float64)
    m = np.max(np.abs(sig)) or 1.0
    sig = sig / m * (10 ** (peak_db / 20))
    data = (np.clip(sig, -1, 1) * 32767).astype("<i2")
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"{name}.wav  {len(sig) / SR:5.2f}s")


# ---------------- shop / till ----------------
def till_beep():
    s = tone(2350, 0.1, 0.05, ((1, 1), (2, 0.15)))
    return fade(s)


def cash_register():
    buf = np.zeros(int(SR * 1.0))
    # mechanical "ka" - drawer latch click + rattle
    click = rng.standard_normal(int(SR * 0.05)) * env(int(SR * 0.05), 0.001, 0.008)
    place(buf, bandpass(click, 1500, 6000) * 0.8, 0.0)
    rattle = rng.standard_normal(int(SR * 0.18)) * env(int(SR * 0.18), 0.01, 0.06)
    place(buf, bandpass(rattle, 300, 2500) * 0.35, 0.04)
    # "ching" - bright bell
    place(buf, bell(2093, 0.9, 0.35) * 0.55 + bell(3136, 0.9, 0.25) * 0.3, 0.1)
    return fade(buf)


def card_pay():
    buf = np.zeros(int(SR * 0.4))
    place(buf, tone(1760, 0.09, 0.05), 0.0)
    place(buf, tone(2350, 0.16, 0.08), 0.12)
    return fade(buf)


def nfc_pay():
    buf = np.zeros(int(SR * 0.55))
    h = ((1, 1), (2, 0.25), (3, 0.08))
    place(buf, tone(1318.5, 0.3, 0.12, h) * 0.7, 0.0)
    place(buf, tone(1975.5, 0.4, 0.16, h), 0.08)
    return fade(buf)


def coin():
    return fade(bell(2637, 0.35, 0.12) * 0.6 + bell(3520, 0.35, 0.08) * 0.4)


# ---------------- player / world ----------------
def footstep(seed):
    r = np.random.default_rng(seed)
    n = int(SR * 0.14)
    s = r.standard_normal(n) * env(n, 0.002, 0.025 + 0.01 * r.random())
    s = bandpass(s, 120 + 60 * r.random(), 1200 + 600 * r.random())
    thump = np.sin(2 * np.pi * (70 + 20 * r.random()) * t(0.14)) * env(n, 0.001, 0.02)
    return fade(s + thump * 0.5)


def engine_loop():
    """1 s seamless loop: whole-number frequencies over exactly 1 s."""
    x = t(1.0)
    base = 40  # Hz (pitch is raised in game with speed)
    s = np.zeros_like(x)
    for h in range(1, 18):
        s += (1 / h ** 0.9) * np.sin(2 * np.pi * base * h * x + rng.random() * 6.28)
    firing = 1 + 0.35 * np.sin(2 * np.pi * 20 * x)          # cylinder pulses
    rumble = np.fft.irfft(np.fft.rfft(rng.standard_normal(len(x))) * (np.fft.rfftfreq(len(x), 1 / SR) < 300), len(x))
    s = s * firing + rumble * 2.0
    return fast_lowpass(s, 900)


def truck_horn():
    x = t(0.9)
    s = np.zeros_like(x)
    for f in (233, 294):
        s += np.sign(np.sin(2 * np.pi * f * x)) * 0.5 + np.sin(2 * np.pi * f * 2 * x) * 0.2
    s = fast_lowpass(s, 1800) * env(len(x), 0.02)
    gate = np.ones_like(x); gate[int(SR * 0.32):int(SR * 0.42)] = 0.0  # "honk honk"
    gate = fast_lowpass(gate, 60)
    return fade(s * gate, 0.01, 0.08)


def door_chime():
    buf = np.zeros(int(SR * 1.6))
    place(buf, bell(1318.5, 1.2, 0.5), 0.0)   # E6
    place(buf, bell(1046.5, 1.2, 0.6), 0.35)  # C6
    return fade(buf, 0.002, 0.2)


def car_door():
    n = int(SR * 0.25)
    s = rng.standard_normal(n) * env(n, 0.001, 0.03)
    s = bandpass(s, 80, 900)
    s += np.sin(2 * np.pi * 60 * t(0.25)) * env(n, 0.001, 0.05)
    return fade(s)


def whistle():
    x = t(0.8)
    f = 2600 + 120 * np.sin(2 * np.pi * 28 * x)            # pea-whistle trill
    ph = 2 * np.cumsum(np.pi * f / SR)
    s = np.sin(ph) * env(len(x), 0.01) + bandpass(rng.standard_normal(len(x)), 2200, 3200) * 0.15
    gate = np.ones_like(x); gate[int(SR * 0.3):int(SR * 0.4)] = 0.0
    return fade(s * fast_lowpass(gate, 50), 0.01, 0.05)


# ---------------- UI ----------------
def ui_click():
    return fade(tone(2800, 0.035, 0.008, ((1, 1), (1.5, 0.3))), 0.0005, 0.005)


def phone_open():
    n = int(SR * 0.22)
    x = t(0.22)
    f = 600 + 900 * x / 0.22
    s = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * x / 0.22) * 0.5
    return fade(s + tone(1567, 0.22, 0.08) * 0.4)


def phone_close():
    return phone_open()[::-1].copy()


def alert_ping():
    buf = np.zeros(int(SR * 0.45))
    h = ((1, 1), (2, 0.2))
    place(buf, tone(880, 0.25, 0.09, h) * 0.8, 0.0)
    place(buf, tone(1174.7, 0.3, 0.12, h), 0.1)
    return fade(buf)


def alert_urgent():
    buf = np.zeros(int(SR * 0.6))
    for k in range(3):
        b = tone(1480, 0.1, None, ((1, 1), (3, 0.3), (5, 0.12))) * env(int(SR * 0.1), 0.003, 0.06)
        place(buf, b, k * 0.15)
    return fade(buf)


def success():
    buf = np.zeros(int(SR * 0.8))
    h = ((1, 1), (2, 0.3), (3, 0.1))
    for k, f in enumerate((1046.5, 1318.5, 1568.0, 2093.0)):
        place(buf, tone(f, 0.4, 0.15, h), k * 0.08)
    return fade(buf)


# ---------------- ambience ----------------
def restaurant_ambience():
    """8 s seamless loop: crowd murmur + cutlery clinks."""
    sec = 8.0
    n = int(SR * sec)
    murmur = np.zeros(n)
    x = t(sec)
    for k in range(6):  # several "voices": band-passed noise with syllable-like AM
        v = bandpass(rng.standard_normal(n), 250 + 60 * k, 1100 + 150 * k)
        rate = 3 + rng.random() * 2.5
        am = np.clip(np.sin(2 * np.pi * rate * x + rng.random() * 6.28) + 0.2 * rng.standard_normal(n).cumsum() / np.sqrt(n), 0, None)
        am = np.fft.irfft(np.fft.rfft(am) * (np.fft.rfftfreq(n, 1 / SR) < 12), n)
        slow = 0.5 + 0.5 * np.sin(2 * np.pi * (k + 1) / sec * x + rng.random() * 6.28)  # whole cycles -> loops
        murmur += v * np.clip(am, 0, None) * slow
    murmur /= np.max(np.abs(murmur))
    clinks = np.zeros(n)
    for _ in range(14):
        f = 3000 + rng.random() * 3000
        c = bell(f, 0.25, 0.04, ((1, 1), (1.6, 0.5), (2.3, 0.3))) * (0.15 + 0.2 * rng.random())
        place(clinks, c, rng.random() * (sec - 0.3))
    # make it loop: whole-cycle modulation + short crossfade of the noise seam
    s = murmur * 0.8 + clinks
    xf = int(SR * 0.25)
    s[:xf] = s[:xf] * np.linspace(0, 1, xf) + s[-xf:] * np.linspace(1, 0, xf)
    return s[:-xf]


# ---------------- music ----------------
def music_loop():
    """Light, relaxed shop music: 90 BPM, Cmaj7-Am7-Dm7-G7 twice with a little melody. Seamless loop."""
    bpm = 90.0
    beat = 60 / bpm
    bars = 8
    sec = bars * 4 * beat
    n = int(SR * sec)
    buf = np.zeros(n + int(SR * 3))   # tail space, folded back to the start

    def epiano(f, dur, vel=1.0):
        x = t(dur)
        s = (np.sin(2 * np.pi * f * x) + 0.35 * np.sin(2 * np.pi * 2 * f * x) * np.exp(-x / 0.3)
             + 0.1 * np.sin(2 * np.pi * 3 * f * x) * np.exp(-x / 0.15))
        trem = 1 + 0.12 * np.sin(2 * np.pi * 4.5 * x)
        return s * env(len(x), 0.006, 0.9) * trem * vel

    def bass(f, dur):
        x = t(dur)
        s = np.sin(2 * np.pi * f * x) + 0.25 * np.sin(2 * np.pi * 2 * f * x)
        return s * env(len(x), 0.01, 0.6)

    def kick():
        x = t(0.25)
        f = 110 * np.exp(-x / 0.04) + 45
        return np.sin(2 * np.pi * np.cumsum(f) / SR) * env(len(x), 0.001, 0.08)

    def hat():
        m = int(SR * 0.06)
        return bandpass(rng.standard_normal(m), 6000, 10000) * env(m, 0.001, 0.015)

    def midi(m):
        return 440 * 2 ** ((m - 69) / 12)

    chords = [  # (bass note, chord notes) as MIDI
        (36, [52, 55, 59, 62]),   # Cmaj7 (E G B D voicing)
        (45, [52, 55, 57, 60]),   # Am7
        (38, [53, 57, 60, 64]),   # Dm7
        (43, [53, 55, 59, 62]),   # G7
    ]
    melody = [  # (bar, beat, midi, beats) - simple, sparse
        (0, 0, 76, 1.5), (0, 2, 74, 0.5), (0, 2.5, 72, 1.5),
        (1, 0, 72, 1), (1, 1, 69, 1), (1, 2, 67, 2),
        (2, 0, 69, 1.5), (2, 1.5, 72, 0.5), (2, 2, 74, 2),
        (3, 0, 71, 1), (3, 1, 74, 1), (3, 2, 79, 2),
        (4, 0, 76, 1), (4, 1, 79, 1), (4, 2, 76, 1), (4, 3, 74, 1),
        (5, 0, 72, 2), (5, 2, 76, 2),
        (6, 0, 77, 1.5), (6, 1.5, 76, 0.5), (6, 2, 74, 2),
        (7, 0, 74, 1), (7, 1, 71, 1), (7, 2, 67, 2),
    ]
    for bar in range(bars):
        root, notes = chords[bar % 4]
        t0 = bar * 4 * beat
        for b in (0, 2.5):  # chord stabs
            for i, m in enumerate(notes):
                place(buf, epiano(midi(m), beat * 2.2, 0.22), t0 + b * beat + i * 0.012)
        place(buf, bass(midi(root), beat * 1.8) * 0.55, t0)
        place(buf, bass(midi(root + 7), beat * 0.9) * 0.4, t0 + 2.5 * beat)
        place(buf, bass(midi(root), beat * 0.9) * 0.45, t0 + 3 * beat)
        for b in range(4):
            if b in (0, 2): place(buf, kick() * 0.5, t0 + b * beat)
            for half in (0, 0.5):
                place(buf, hat() * (0.12 if half else 0.18), t0 + (b + half) * beat)
    for bar, b, m, d in melody:
        place(buf, epiano(midi(m), d * beat * 1.4, 0.32), bar * 4 * beat + b * beat)
    out = buf[:n].copy()
    out[: len(buf) - n] += buf[n:]   # fold the reverb-ish tails over the loop point
    # tiny "room": a couple of soft echoes, also wrapped
    for delay, g in ((0.11, 0.18), (0.23, 0.1)):
        out += np.roll(out, int(SR * delay)) * g
    return fast_lowpass(out, 7000)


# ---------------- stock / NPC work ----------------
def box_pickup():
    n = int(SR * 0.22)
    s = bandpass(rng.standard_normal(n), 150, 1400) * env(n, 0.004, 0.05)       # cardboard scrape
    s += np.sin(2 * np.pi * 95 * t(0.22)) * env(n, 0.002, 0.04) * 0.6
    return fade(s)


def box_drop():
    n = int(SR * 0.3)
    s = bandpass(rng.standard_normal(n), 80, 900) * env(n, 0.001, 0.04)
    s += np.sin(2 * np.pi * 62 * t(0.3)) * env(n, 0.001, 0.07)
    return fade(s)


def shelf_stock():
    """Products slid onto a shelf: a few quick soft knocks + rustle."""
    buf = np.zeros(int(SR * 0.45))
    for k in range(3):
        m = int(SR * 0.06)
        knock = bandpass(rng.standard_normal(m), 400, 3000) * env(m, 0.001, 0.012)
        knock += np.sin(2 * np.pi * (300 + 80 * k) * t(0.06)) * env(m, 0.001, 0.015) * 0.5
        place(buf, knock * (0.9 - 0.15 * k), 0.02 + k * 0.11)
    rustle = bandpass(rng.standard_normal(len(buf)), 2500, 7000) * env(len(buf), 0.03, 0.12) * 0.25
    return fade(buf + rustle)


def item_pick(seed):
    r = np.random.default_rng(seed)
    n = int(SR * 0.18)
    s = bandpass(r.standard_normal(n), 1500 + 800 * r.random(), 6500) * env(n, 0.01, 0.05)   # packet rustle
    s += np.sin(2 * np.pi * (500 + 300 * r.random()) * t(0.18)) * env(n, 0.001, 0.01) * 0.4  # tap on shelf
    return fade(s)


def sizzle():
    """2 s seamless loop-ish frying sound (played repeatedly while a chef cooks)."""
    n = int(SR * 2.0)
    s = bandpass(rng.standard_normal(n), 2500, 9000) * 0.5
    crackle = np.zeros(n)
    for _ in range(90):
        m = int(SR * 0.008)
        place(crackle, rng.standard_normal(m) * env(m, 0.0005, 0.002) * rng.random(), rng.random() * 1.98)
    am = 0.7 + 0.3 * np.sin(2 * np.pi * 1.5 * t(2.0))
    return fade((s * am + crackle * 1.4), 0.15, 0.25)


def plate_clink():
    buf = np.zeros(int(SR * 0.6))
    place(buf, bell(1850, 0.5, 0.12, ((1, 1), (2.32, 0.5), (4.1, 0.25))) * 0.8, 0.0)
    place(buf, bell(2400, 0.4, 0.08, ((1, 1), (2.7, 0.4))) * 0.4, 0.06)
    m = int(SR * 0.08)
    place(buf, bandpass(rng.standard_normal(m), 300, 2500) * env(m, 0.001, 0.015) * 0.5, 0.0)  # set down on the table
    return fade(buf)


def mop():
    n = int(SR * 0.6)
    x = t(0.6)
    s = bandpass(rng.standard_normal(n), 600, 3500)
    sweep = np.sin(np.pi * x / 0.6) ** 2 * (0.6 + 0.4 * np.sin(2 * np.pi * 3.3 * x))
    return fade(s * sweep, 0.02, 0.05)


def talk(seed):
    """Sims-style gibberish: a few short vowel-like syllables (no real words)."""
    r = np.random.default_rng(seed)
    syll = 3 + int(r.random() * 3)
    buf = np.zeros(int(SR * (0.12 * syll + 0.15)))
    base = 140 + 120 * r.random()
    for k in range(syll):
        d = 0.08 + 0.05 * r.random()
        x = t(d)
        f0 = base * (1 + 0.25 * (r.random() - 0.5)) * (1 + 0.15 * np.sin(np.pi * x / d))
        ph = 2 * np.pi * np.cumsum(f0) / SR
        voice = sum(np.sin(h * ph) / h for h in range(1, 12))      # buzzy voice source
        f1, f2 = 400 + 500 * r.random(), 1000 + 1200 * r.random()  # random vowel
        voice = bandpass(voice, f1 * 0.6, f2 * 1.3)
        voice *= np.sin(np.pi * x / d) ** 1.5
        place(buf, voice, k * 0.12)
    return fade(buf)


if __name__ == "__main__":
    sfx = os.path.join(OUT, "SFX"); amb = os.path.join(OUT, "Ambience"); mus = os.path.join(OUT, "Music")
    jobs = [
        (sfx, "SFX_TillBeep", till_beep), (sfx, "SFX_CashRegister", cash_register), (sfx, "SFX_CardPay", card_pay),
        (sfx, "SFX_NfcPay", nfc_pay), (sfx, "SFX_Coin", coin),
        (sfx, "SFX_TruckHorn", truck_horn), (sfx, "SFX_DoorChime", door_chime), (sfx, "SFX_CarDoor", car_door),
        (sfx, "SFX_Whistle", whistle), (sfx, "SFX_UiClick", ui_click), (sfx, "SFX_PhoneOpen", phone_open),
        (sfx, "SFX_PhoneClose", phone_close), (sfx, "SFX_AlertPing", alert_ping), (sfx, "SFX_AlertUrgent", alert_urgent),
        (sfx, "SFX_Success", success),
        (amb, "AMB_CarEngineLoop", engine_loop), (amb, "AMB_RestaurantLoop", restaurant_ambience),
        (mus, "MUS_ShopLoop", music_loop),
    ]
    for i in range(4):
        jobs.append((sfx, f"SFX_Footstep{i + 1}", (lambda k=i: footstep(100 + k))))
    jobs += [(sfx, "SFX_BoxPickup", box_pickup), (sfx, "SFX_BoxDrop", box_drop), (sfx, "SFX_ShelfStock", shelf_stock),
             (sfx, "SFX_Sizzle", sizzle), (sfx, "SFX_PlateClink", plate_clink), (sfx, "SFX_Mop", mop)]
    for i in range(3):
        jobs.append((sfx, f"SFX_ItemPick{i + 1}", (lambda k=i: item_pick(200 + k))))
    for i in range(4):
        jobs.append((sfx, f"SFX_Talk{i + 1}", (lambda k=i: talk(300 + k))))
    for folder, name, fn in jobs:
        OUT_SAVE = OUT
        OUT = folder
        write(name, fn(), -6.0 if name.startswith("MUS") else -3.0)
        OUT = OUT_SAVE
