import io
import math
import os
import wave
import numpy as np

PROJECT_ROOT = r"C:\Lap trinh game\Save file\KhiVanChiTu"
AUDIO_ROOT = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "AudioDrop")
SFX_DIR = os.path.join(AUDIO_ROOT, "SFX")
MOB_DIR = os.path.join(AUDIO_ROOT, "Monsters")
AMB_DIR = os.path.join(AUDIO_ROOT, "Ambience")

for d in (SFX_DIR, MOB_DIR, AMB_DIR):
    os.makedirs(d, exist_ok=True)

SR_SFX = 22050
SR_AMB = 22050
RNG = np.random.default_rng(20261207)


def save_wav(path, audio, sr=SR_SFX, peak_db=-1.5):
    x = np.asarray(audio, dtype=np.float64)
    if x.ndim == 1:
        ch = 1
        peak = np.max(np.abs(x)) if len(x) else 0.0
    else:
        ch = x.shape[1]
        peak = np.max(np.abs(x)) if x.size else 0.0
    if peak > 1e-7:
        target = 10.0 ** (peak_db / 20.0)
        x = x * (target / peak)
    x = np.clip(x, -0.98, 0.98)
    pcm = (x * 32767.0).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(ch)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def remove_legacy_ogg(folder, stems):
    for stem in stems:
        p = os.path.join(folder, stem + ".ogg")
        if os.path.exists(p):
            os.remove(p)
        pm = p + ".meta"
        if os.path.exists(pm):
            os.remove(pm)


def lowpass(x, cutoff, sr=SR_SFX, passes=2):
    rc = 1.0 / (2.0 * np.pi * max(20.0, cutoff))
    dt = 1.0 / sr
    a = dt / (rc + dt)
    y = x.astype(np.float64).copy()
    for _ in range(passes):
        # Fast vectorized-ish IIR via simple recurrence
        out = np.empty_like(y)
        acc = y[0]
        for i in range(len(y)):
            acc += a * (y[i] - acc)
            out[i] = acc
        y = out
    return y


def highpass(x, cutoff, sr=SR_SFX):
    return x - lowpass(x, cutoff, sr, passes=1)


def bandpass(x, lo, hi, sr=SR_SFX):
    return highpass(lowpass(x, hi, sr, passes=2), lo, sr)


def pink_noise(n):
    white = RNG.standard_normal(n)
    # 3-band weighted sum approximating smooth -3dB/oct pink spectrum
    return 0.50 * lowpass(white, 900, passes=1) + 0.35 * lowpass(white, 2800, passes=1) + 0.15 * white


def env_ad(n, attack_s, decay_pow=2.2, sr=SR_SFX):
    t = np.linspace(0.0, 1.0, n, endpoint=False)
    a_n = max(2, int(attack_s * sr))
    e = np.ones(n, dtype=np.float64)
    if a_n < n:
        e[:a_n] = np.linspace(0.0, 1.0, a_n) ** 0.7
        e[a_n:] = (1.0 - np.linspace(0.0, 1.0, n - a_n)) ** decay_pow
    return e


def sweep_sine(n, f0, f1, sr=SR_SFX, curve=1.0):
    u = np.linspace(0.0, 1.0, n, endpoint=False) ** curve
    freqs = f0 + (f1 - f0) * u
    phase = 2.0 * np.pi * np.cumsum(freqs) / sr
    return np.sin(phase)


def bell_tone(n, freq, sr=SR_SFX, decay=3.5, brightness=0.45):
    t = np.arange(n) / sr
    sig = (
        1.00 * np.sin(2 * np.pi * freq * t) * np.exp(-t * decay)
        + brightness * 0.42 * np.sin(2 * np.pi * freq * 2.002 * t) * np.exp(-t * decay * 1.7)
        + brightness * 0.22 * np.sin(2 * np.pi * freq * 3.01 * t) * np.exp(-t * decay * 2.5)
        + brightness * 0.10 * np.sin(2 * np.pi * freq * 4.52 * t) * np.exp(-t * decay * 3.6)
    )
    a = min(int(sr * 0.004), n // 4)
    if a > 1:
        sig[:a] *= np.linspace(0, 1, a)
    return sig


def fade_edges(x, fi_s=0.004, fo_s=0.015, sr=SR_SFX):
    y = x.copy()
    fi = min(int(sr * fi_s), len(y) // 4)
    fo = min(int(sr * fo_s), len(y) // 4)
    if fi > 1:
        y[:fi] *= np.linspace(0, 1, fi)
    if fo > 1:
        y[-fo:] *= np.linspace(1, 0, fo)
    return y


def make_seamless_loop(stereo, crossfade_s=1.2, sr=SR_AMB):
    cf = int(sr * crossfade_s)
    core = stereo[:-cf].copy()
    tail = stereo[-cf:]
    w = np.linspace(0.0, 1.0, cf)[:, None]
    # Equal-power crossfade tail into head so loop seam is 100% inaudible
    core[:cf] = core[:cf] * np.sin(w * np.pi * 0.5) + tail * np.cos(w * np.pi * 0.5)
    return core


# =========================================================
# 1. SWORD & COMBAT SFX (NON-REPETITIVE, SILKY, ANTI-FATIGUE)
# =========================================================
def build_sword_sfx():
    # 1a. 4 Warm Melee Blade Slashes (0.14 - 0.17s)
    melee_specs = [
        (0.155, 620, 2100, 1450, 780),
        (0.145, 720, 2400, 1650, 860),
        (0.165, 560, 1950, 1320, 700),
        (0.150, 680, 2280, 1580, 820),
    ]
    for idx, (dur, lo, hi, f0, f1) in enumerate(melee_specs, 1):
        n = int(SR_SFX * dur)
        whoosh = bandpass(pink_noise(n), lo, hi) * env_ad(n, 0.016, 2.4)
        steel = sweep_sine(n, f0, f1, curve=0.65) * env_ad(n, 0.005, 4.2) * 0.24
        body = sweep_sine(n, 290, 125, curve=0.8) * env_ad(n, 0.008, 3.0) * 0.22
        sig = fade_edges(whoosh * 0.78 + steel + body, 0.003, 0.018)
        save_wav(os.path.join(SFX_DIR, f"sfx_sword_melee_0{idx}.wav"), sig, peak_db=-3.0)

    # Default sword_hit fallback (warm, non-harsh)
    n = int(SR_SFX * 0.13)
    sig_def = fade_edges(
        bandpass(pink_noise(n), 850, 2400) * env_ad(n, 0.010, 2.6) * 0.65
        + sweep_sine(n, 1300, 740, curve=0.7) * env_ad(n, 0.004, 4.5) * 0.28,
        0.003, 0.015
    )
    save_wav(os.path.join(SFX_DIR, "sfx_sword_hit.wav"), sig_def, peak_db=-4.0)

    # 1b. 4 Ultra-Silky Flying Sword Jade Zips (0.085 - 0.105s, soft, zero ear fatigue!)
    fly_specs = [
        (0.090, 1150, 3100, 1850, 1280),
        (0.085, 1280, 3350, 2040, 1420),
        (0.098, 1050, 2850, 1680, 1160),
        (0.092, 1200, 3200, 1940, 1340),
    ]
    for idx, (dur, lo, hi, f0, f1) in enumerate(fly_specs, 1):
        n = int(SR_SFX * dur)
        air = bandpass(pink_noise(n), lo, hi) * env_ad(n, 0.012, 2.8) * 0.52
        glint = sweep_sine(n, f0, f1, curve=0.8) * env_ad(n, 0.006, 4.8) * 0.26
        sig = fade_edges(air + glint, 0.004, 0.016)
        save_wav(os.path.join(SFX_DIR, f"sfx_flying_sword_0{idx}.wav"), sig, peak_db=-5.5)

    # 1c. 3 Crystalline Pentatonic Crit Chimes (distinct from slash, silky!)
    crit_freqs = [1046.5, 1174.7, 1318.5]  # C6, D6, E6 soft jade tones
    for idx, freq in enumerate(crit_freqs, 1):
        n = int(SR_SFX * 0.24)
        chime = bell_tone(n, freq, decay=11.5, brightness=0.35) * 0.65
        sub = bell_tone(n, freq * 0.5, decay=14.0, brightness=0.2) * 0.35
        spark = bandpass(pink_noise(n), 2200, 4600) * env_ad(n, 0.004, 6.0) * 0.18
        sig = fade_edges(chime + sub + spark, 0.003, 0.025)
        save_wav(os.path.join(SFX_DIR, f"sfx_sword_crit_0{idx}.wav"), sig, peak_db=-3.5)

    # 1d. 2 PvP Sword Clash Impacts (metallic harmonic ring + crisp spark)
    for idx, base_f in enumerate([880.0, 987.8], 1):
        n = int(SR_SFX * 0.28)
        ring = bell_tone(n, base_f, decay=9.0, brightness=0.65) * 0.55 + bell_tone(n, base_f * 1.498, decay=11.0, brightness=0.45) * 0.35
        clink = bandpass(pink_noise(n), 1800, 5200) * env_ad(n, 0.003, 7.5) * 0.45
        sig = fade_edges(ring + clink, 0.002, 0.03)
        save_wav(os.path.join(SFX_DIR, f"sfx_sword_clash_0{idx}.wav"), sig, peak_db=-2.2)


# =========================================================
# 2. SKILLS, BOSS SHIELD, ALCHEMY, FORGE, BREAKTHROUGH, UI
# =========================================================
def build_gameplay_sfx():
    # Boss Shield Activate / Hit / Break / Expire
    n = int(SR_SFX * 0.48)
    sh_act = (
        sweep_sine(n, 220, 440, curve=0.7) * env_ad(n, 0.08, 2.0) * 0.45
        + bell_tone(n, 587.3, decay=4.5, brightness=0.35) * 0.55
        + bandpass(pink_noise(n), 900, 2600) * env_ad(n, 0.06, 2.4) * 0.22
    )
    save_wav(os.path.join(SFX_DIR, "sfx_boss_shield_activate.wav"), fade_edges(sh_act, 0.01, 0.05), peak_db=-2.5)

    n = int(SR_SFX * 0.14)
    sh_hit = bell_tone(n, 740.0, decay=18.0, brightness=0.35) * 0.65 + bandpass(pink_noise(n), 1500, 3800) * env_ad(n, 0.004, 5.5) * 0.30
    save_wav(os.path.join(SFX_DIR, "sfx_boss_shield_hit.wav"), fade_edges(sh_hit, 0.002, 0.02), peak_db=-4.0)

    n = int(SR_SFX * 0.58)
    sh_brk = (
        sweep_sine(n, 160, 48, curve=0.5) * env_ad(n, 0.006, 2.8) * 0.65
        + bandpass(pink_noise(n), 1400, 6200) * env_ad(n, 0.005, 3.6) * 0.55
        + bell_tone(n, 1318.5, decay=7.0, brightness=0.6) * 0.35
        + bell_tone(n, 1760.0, decay=9.0, brightness=0.5) * 0.25
    )
    save_wav(os.path.join(SFX_DIR, "sfx_boss_shield_break.wav"), fade_edges(sh_brk, 0.003, 0.06), peak_db=-1.5)

    n = int(SR_SFX * 0.36)
    sh_exp = sweep_sine(n, 440, 185, curve=1.2) * env_ad(n, 0.02, 2.4) * 0.55 + bandpass(pink_noise(n), 500, 1600) * env_ad(n, 0.02, 2.2) * 0.30
    save_wav(os.path.join(SFX_DIR, "sfx_boss_shield_expire.wav"), fade_edges(sh_exp, 0.006, 0.04), peak_db=-3.5)

    # Skill 0: Loi Phat (Thunder crack + warm low rumble)
    n = int(SR_SFX * 0.78)
    lp = (
        bandpass(pink_noise(n), 1200, 6000) * env_ad(n, 0.004, 4.8) * 0.72
        + lowpass(pink_noise(n), 240, passes=2) * env_ad(n, 0.015, 1.8) * 0.85
        + sweep_sine(n, 190, 46, curve=0.55) * env_ad(n, 0.006, 2.4) * 0.55
    )
    save_wav(os.path.join(SFX_DIR, "sfx_skill_loiphat.wav"), fade_edges(lp, 0.003, 0.08), peak_db=-1.5)

    # Skill 1: Am Duong (Yin-Yang swirling pentatonic chord + soft wind)
    n = int(SR_SFX * 0.75)
    ad = (
        bell_tone(n, 392.0, decay=3.6, brightness=0.35) * 0.50
        + bell_tone(n, 587.3, decay=4.2, brightness=0.30) * 0.40
        + sweep_sine(n, 260, 520, curve=0.8) * env_ad(n, 0.12, 2.2) * 0.25
        + bandpass(pink_noise(n), 450, 1800) * env_ad(n, 0.10, 2.0) * 0.25
    )
    save_wav(os.path.join(SFX_DIR, "sfx_skill_amduong.wav"), fade_edges(ad, 0.015, 0.09), peak_db=-2.2)

    # Skill 2: Van Kiem Quy Tong (Cascading sword chime flurry + sweeping blade wind)
    n = int(SR_SFX * 0.90)
    vk = bandpass(pink_noise(n), 900, 3800) * env_ad(n, 0.06, 1.9) * 0.45
    notes = [587.3, 659.3, 784.0, 880.0, 1174.7, 1318.5, 1568.0]
    for i, f in enumerate(notes):
        st = int(SR_SFX * (0.04 + i * 0.075))
        rem = n - st
        if rem > 100:
            vk[st:] += bell_tone(rem, f, decay=7.5, brightness=0.45) * 0.30
    save_wav(os.path.join(SFX_DIR, "sfx_skill_vankiem.wav"), fade_edges(vk, 0.008, 0.09), peak_db=-1.8)

    # Skill 3: An Chuong (Deep heavenly palm boom + resonant shockwave)
    n = int(SR_SFX * 0.72)
    ac = (
        sweep_sine(n, 165, 38, curve=0.45) * env_ad(n, 0.005, 2.0) * 0.95
        + lowpass(pink_noise(n), 320, passes=2) * env_ad(n, 0.008, 2.2) * 0.75
        + bell_tone(n, 196.0, decay=4.5, brightness=0.35) * 0.35
    )
    save_wav(os.path.join(SFX_DIR, "sfx_skill_anchuong.wav"), fade_edges(ac, 0.003, 0.08), peak_db=-1.2)

    # Sword Riding activation
    n = int(SR_SFX * 0.52)
    sr_sfx = (
        bandpass(pink_noise(n), 650, 2600) * env_ad(n, 0.08, 2.1) * 0.55
        + sweep_sine(n, 330, 660, curve=0.75) * env_ad(n, 0.06, 2.6) * 0.35
        + bell_tone(n, 880.0, decay=6.5, brightness=0.30) * 0.35
    )
    save_wav(os.path.join(SFX_DIR, "sfx_sword_riding.wav"), fade_edges(sr_sfx, 0.01, 0.06), peak_db=-2.8)

    # Alchemy Start / OK / Fail
    n = int(SR_SFX * 0.50)
    alc_st = bandpass(pink_noise(n), 280, 1500) * env_ad(n, 0.06, 2.0) * 0.70 + sweep_sine(n, 140, 280, curve=0.8) * env_ad(n, 0.05, 2.4) * 0.35
    save_wav(os.path.join(SFX_DIR, "sfx_alchemy_start.wav"), fade_edges(alc_st, 0.01, 0.06), peak_db=-2.8)

    n = int(SR_SFX * 0.68)
    alc_ok = np.zeros(n)
    for i, f in enumerate([523.25, 659.25, 783.99, 1046.5]):
        st = int(SR_SFX * i * 0.085)
        alc_ok[st:] += bell_tone(n - st, f, decay=5.5, brightness=0.38) * 0.45
    save_wav(os.path.join(SFX_DIR, "sfx_alchemy_ok.wav"), fade_edges(alc_ok, 0.005, 0.08), peak_db=-2.2)

    n = int(SR_SFX * 0.46)
    alc_fl = bandpass(pink_noise(n), 500, 2200) * env_ad(n, 0.01, 2.5) * 0.55 + sweep_sine(n, 210, 95, curve=1.0) * env_ad(n, 0.008, 3.0) * 0.45
    save_wav(os.path.join(SFX_DIR, "sfx_alchemy_fail.wav"), fade_edges(alc_fl, 0.005, 0.06), peak_db=-3.0)

    # Sword Forge Charge / Merge OK / Merge Fail
    n = int(SR_SFX * 0.55)
    chg = sweep_sine(n, 240, 620, curve=1.3) * env_ad(n, 0.25, 1.5) * 0.45 + bandpass(pink_noise(n), 700, 2200) * env_ad(n, 0.20, 1.8) * 0.30
    save_wav(os.path.join(SFX_DIR, "sfx_sword_forge_charge.wav"), fade_edges(chg, 0.02, 0.05), peak_db=-3.2)

    n = int(SR_SFX * 0.72)
    m_ok = bell_tone(n, 659.25, decay=4.5, brightness=0.55) * 0.45
    st2 = int(SR_SFX * 0.10)
    m_ok[st2:] += bell_tone(n - st2, 987.77, decay=4.2, brightness=0.55) * 0.50
    st3 = int(SR_SFX * 0.20)
    m_ok[st3:] += bell_tone(n - st3, 1318.5, decay=4.8, brightness=0.50) * 0.42
    save_wav(os.path.join(SFX_DIR, "sfx_sword_merge_ok.wav"), fade_edges(m_ok, 0.004, 0.08), peak_db=-2.0)

    n = int(SR_SFX * 0.38)
    m_fl = bell_tone(n, 293.7, decay=8.5, brightness=0.25) * 0.55 + bell_tone(n, 261.6, decay=7.5, brightness=0.20) * 0.45
    save_wav(os.path.join(SFX_DIR, "sfx_sword_merge_fail.wav"), fade_edges(m_fl, 0.004, 0.05), peak_db=-3.2)

    # Tribulation Strike / Breakthrough Minor & Major
    n = int(SR_SFX * 0.95)
    trib = (
        bandpass(pink_noise(n), 1400, 6800) * env_ad(n, 0.003, 5.2) * 0.80
        + lowpass(pink_noise(n), 210, passes=2) * env_ad(n, 0.015, 1.4) * 0.90
        + sweep_sine(n, 210, 42, curve=0.45) * env_ad(n, 0.004, 2.0) * 0.65
    )
    save_wav(os.path.join(SFX_DIR, "sfx_tribulation_strike.wav"), fade_edges(trib, 0.002, 0.12), peak_db=-1.2)

    n = int(SR_SFX * 0.85)
    bt = np.zeros(n)
    for i, f in enumerate([440.0, 554.37, 659.25, 880.0]):
        st = int(SR_SFX * i * 0.09)
        bt[st:] += bell_tone(n - st, f, decay=4.0, brightness=0.42) * 0.45
    save_wav(os.path.join(SFX_DIR, "sfx_breakthrough.wav"), fade_edges(bt, 0.005, 0.10), peak_db=-2.0)

    n = int(SR_SFX * 1.45)
    btm = (
        bell_tone(n, 146.83, decay=2.0, brightness=0.55) * 0.70  # grand temple gong D3
        + sweep_sine(n, 110, 55, curve=0.6) * env_ad(n, 0.01, 2.2) * 0.40
    )
    for i, f in enumerate([587.33, 659.25, 880.0, 1174.66, 1318.51]):
        st = int(SR_SFX * (0.08 + i * 0.11))
        btm[st:] += bell_tone(n - st, f, decay=3.2, brightness=0.45) * 0.34
    save_wav(os.path.join(SFX_DIR, "sfx_breakthrough_major.wav"), fade_edges(btm, 0.006, 0.18), peak_db=-1.5)

    # UI Click / Error / Loot Rare / PvP Invite
    n = int(SR_SFX * 0.058)
    clk = bell_tone(n, 920.0, decay=48.0, brightness=0.22) * 0.60 + sweep_sine(n, 540, 260, curve=0.8) * env_ad(n, 0.002, 6.0) * 0.35
    save_wav(os.path.join(SFX_DIR, "sfx_ui_click.wav"), fade_edges(clk, 0.001, 0.010), peak_db=-4.5)

    n = int(SR_SFX * 0.16)
    err = np.zeros(n)
    half = n // 2
    err[:half] += bell_tone(half, 310.0, decay=26.0, brightness=0.18) * 0.70
    err[half:] += bell_tone(n - half, 240.0, decay=22.0, brightness=0.18) * 0.75
    save_wav(os.path.join(SFX_DIR, "sfx_ui_error.wav"), fade_edges(err, 0.002, 0.02), peak_db=-3.5)

    n = int(SR_SFX * 0.62)
    loot = np.zeros(n)
    for i, f in enumerate([783.99, 987.77, 1174.66, 1567.98]):
        st = int(SR_SFX * i * 0.07)
        loot[st:] += bell_tone(n - st, f, decay=6.5, brightness=0.40) * 0.42
    save_wav(os.path.join(SFX_DIR, "sfx_loot_rare.wav"), fade_edges(loot, 0.004, 0.08), peak_db=-2.4)

    n = int(SR_SFX * 0.52)
    pvp = sweep_sine(n, 140, 62, curve=0.5) * env_ad(n, 0.005, 3.2) * 0.65 + bell_tone(n, 784.0, decay=5.2, brightness=0.45) * 0.50
    save_wav(os.path.join(SFX_DIR, "sfx_pvp_invite.wav"), fade_edges(pvp, 0.004, 0.06), peak_db=-2.2)


# =========================================================
# 3. CLEAN MONSTER SFX (REPLACING OLD VIDEO-RIPPED .OGG)
# =========================================================
def build_monster_sfx():
    remove_legacy_ogg(MOB_DIR, ["mob_beast_pack", "mob_armored_pack", "mob_boss_roar"])

    def synth_growl(dur, f0, f1, grit=0.45):
        n = int(SR_SFX * dur)
        t = np.arange(n) / SR_SFX
        carrier = sweep_sine(n, f0, f1, curve=0.8)
        mod = 1.0 + 0.38 * np.sin(2 * np.pi * (24.0 + 8.0 * np.sin(2 * np.pi * 3.0 * t)) * t)
        throat = bandpass(pink_noise(n), f1 * 1.2, f0 * 4.5) * grit
        return fade_edges((carrier * mod * 0.58 + throat) * env_ad(n, 0.025, 1.9), 0.008, 0.04)

    # Beast
    save_wav(os.path.join(MOB_DIR, "mob_beast_spawn.wav"), synth_growl(0.38, 175, 115, 0.38), peak_db=-4.0)
    save_wav(os.path.join(MOB_DIR, "mob_beast_attack.wav"), synth_growl(0.24, 240, 145, 0.45), peak_db=-3.5)
    save_wav(os.path.join(MOB_DIR, "mob_beast_hurt.wav"), synth_growl(0.18, 290, 180, 0.35), peak_db=-4.5)
    save_wav(os.path.join(MOB_DIR, "mob_beast_death.wav"), synth_growl(0.42, 195, 78, 0.40), peak_db=-3.8)

    # Avian
    def synth_screech(dur, f0, f1):
        n = int(SR_SFX * dur)
        t = np.arange(n) / SR_SFX
        vib = np.sin(2 * np.pi * 18.0 * t) * 45.0
        u = np.linspace(0, 1, n)
        ph = 2 * np.pi * np.cumsum(f0 + (f1 - f0) * u + vib) / SR_SFX
        s = np.sin(ph) * 0.55 + bandpass(pink_noise(n), 1200, 3200) * 0.25
        return fade_edges(s * env_ad(n, 0.015, 2.2), 0.006, 0.03)

    save_wav(os.path.join(MOB_DIR, "mob_avian_attack.wav"), synth_screech(0.24, 1380, 920), peak_db=-4.5)
    save_wav(os.path.join(MOB_DIR, "mob_avian_hurt.wav"), synth_screech(0.17, 1520, 1180), peak_db=-5.0)
    save_wav(os.path.join(MOB_DIR, "mob_avian_death.wav"), synth_screech(0.36, 1240, 560), peak_db=-4.5)

    # Armored / Golem (stone thud + deep chime, NO sword.mp3 spam!)
    def synth_stone(dur, f0, f1):
        n = int(SR_SFX * dur)
        thud = sweep_sine(n, f0, f1, curve=0.5) * env_ad(n, 0.005, 2.6) * 0.72
        grit = bandpass(pink_noise(n), 320, 1450) * env_ad(n, 0.008, 3.0) * 0.45
        return fade_edges(thud + grit, 0.003, 0.035)

    save_wav(os.path.join(MOB_DIR, "mob_armored_attack.wav"), synth_stone(0.28, 155, 58), peak_db=-3.0)
    save_wav(os.path.join(MOB_DIR, "mob_armored_hurt.wav"), synth_stone(0.16, 280, 120), peak_db=-4.5)
    save_wav(os.path.join(MOB_DIR, "mob_armored_death.wav"), synth_stone(0.45, 135, 42), peak_db=-2.8)

    # Spirit Insect
    def synth_chitter(dur, f0, f1):
        n = int(SR_SFX * dur)
        t = np.arange(n) / SR_SFX
        pulse = (0.5 + 0.5 * np.sin(2 * np.pi * 42.0 * t)) ** 2
        s = (sweep_sine(n, f0, f1) * 0.48 + bandpass(pink_noise(n), 1400, 3400) * 0.35) * pulse
        return fade_edges(s * env_ad(n, 0.01, 2.0), 0.005, 0.025)

    save_wav(os.path.join(MOB_DIR, "mob_insect_attack.wav"), synth_chitter(0.22, 920, 640), peak_db=-4.5)
    save_wav(os.path.join(MOB_DIR, "mob_insect_hurt.wav"), synth_chitter(0.15, 1120, 820), peak_db=-5.0)
    save_wav(os.path.join(MOB_DIR, "mob_insect_death.wav"), synth_chitter(0.32, 860, 380), peak_db=-4.5)

    # Boss (deep cinematic resonant roar / heavy slam / hurt / death)
    n = int(SR_SFX * 0.92)
    t = np.arange(n) / SR_SFX
    roar = (
        sweep_sine(n, 135, 52, curve=0.7) * (1.0 + 0.45 * np.sin(2 * np.pi * 19.0 * t)) * 0.65
        + lowpass(pink_noise(n), 360, passes=2) * 0.55
        + bandpass(pink_noise(n), 360, 1100) * 0.30
    ) * env_ad(n, 0.08, 1.5)
    save_wav(os.path.join(MOB_DIR, "mob_boss_roar.wav"), fade_edges(roar, 0.015, 0.12), peak_db=-1.5)
    save_wav(os.path.join(MOB_DIR, "mob_boss_attack.wav"), synth_stone(0.42, 130, 42), peak_db=-2.0)
    save_wav(os.path.join(MOB_DIR, "mob_boss_hurt.wav"), synth_growl(0.24, 165, 95, 0.45), peak_db=-3.0)
    save_wav(os.path.join(MOB_DIR, "mob_boss_death.wav"), fade_edges(roar * sweep_sine(n, 1.0, 0.35), 0.01, 0.15), peak_db=-1.8)


# =========================================================
# 4. CLEAN SEAMLESS 9-ZONE AMBIENCE LOOPS (STEREO, WARM, SOFT)
# =========================================================
def build_ambience_loops():
    remove_legacy_ogg(AMB_DIR, ["amb_act1_meadow", "amb_act2_wasteland", "amb_tribulation_storm"])

    def synth_breeze_loop(dur_s, lo, hi, mod_hz, drone_freq=0.0, chimes=None, thunder=False):
        total_s = dur_s + 1.2
        n = int(SR_AMB * total_s)
        t = np.arange(n) / SR_AMB
        l_n = bandpass(pink_noise(n), lo, hi, SR_AMB) * (0.68 + 0.32 * np.sin(2 * np.pi * mod_hz * t))
        r_n = bandpass(pink_noise(n), lo * 1.04, hi * 0.96, SR_AMB) * (0.68 + 0.32 * np.sin(2 * np.pi * mod_hz * t + 1.3))
        stereo = np.stack([l_n, r_n], axis=1)

        if drone_freq > 0:
            dr = (
                0.22 * np.sin(2 * np.pi * drone_freq * t)
                + 0.10 * np.sin(2 * np.pi * drone_freq * 1.5 * t)
            ) * (0.85 + 0.15 * np.sin(2 * np.pi * 0.22 * t))
            stereo[:, 0] += dr
            stereo[:, 1] += dr * 0.95

        if chimes:
            for pos_s, freq, pan in chimes:
                st = int(SR_AMB * pos_s)
                ln = min(int(SR_AMB * 1.4), n - st)
                if ln > 200:
                    b = bell_tone(ln, freq, SR_AMB, decay=2.8, brightness=0.22) * 0.14
                    stereo[st:st + ln, 0] += b * (1.0 - pan)
                    stereo[st:st + ln, 1] += b * pan

        if thunder:
            for pos_s in (1.1, 4.2):
                st = int(SR_AMB * pos_s)
                ln = min(int(SR_AMB * 1.8), n - st)
                if ln > 200:
                    th = lowpass(pink_noise(ln), 170, SR_AMB, passes=2) * env_ad(ln, 0.12, 1.8, SR_AMB) * 0.95
                    stereo[st:st + ln, 0] += th
                    stereo[st:st + ln, 1] += th * 0.92

        return make_seamless_loop(stereo, 1.2, SR_AMB)

    zones = {
        "amb_menu_mountain": synth_breeze_loop(7.0, 180, 920, 0.18, drone_freq=146.8, chimes=[(1.2, 587.3, 0.3), (4.4, 880.0, 0.7)]),
        "amb_act1_meadow": synth_breeze_loop(7.0, 220, 1150, 0.22, chimes=[(1.6, 1318.5, 0.25), (2.0, 1568.0, 0.28), (5.0, 1174.7, 0.72)]),
        "amb_act2_wasteland": synth_breeze_loop(7.0, 160, 780, 0.28, drone_freq=110.0),
        "amb_act3_jadepeaks": synth_breeze_loop(7.0, 210, 1080, 0.16, drone_freq=164.8, chimes=[(2.0, 784.0, 0.65), (5.2, 1046.5, 0.35)]),
        "amb_demon_tower": synth_breeze_loop(7.0, 90, 480, 0.14, drone_freq=82.4),
        "amb_secret_sword": synth_breeze_loop(7.0, 260, 1350, 0.20, drone_freq=196.0, chimes=[(1.5, 987.8, 0.4), (4.6, 1174.7, 0.6)]),
        "amb_secret_herb": synth_breeze_loop(7.0, 240, 1250, 0.24, chimes=[(1.0, 880.0, 0.3), (3.8, 1046.5, 0.7), (5.5, 1318.5, 0.45)]),
        "amb_secret_ore": synth_breeze_loop(7.0, 85, 540, 0.15, drone_freq=98.0, chimes=[(2.8, 659.3, 0.55)]),
        "amb_tribulation_storm": synth_breeze_loop(6.5, 130, 1350, 0.42, drone_freq=73.4, thunder=True),
    }
    for name, audio in zones.items():
        save_wav(os.path.join(AMB_DIR, name + ".wav"), audio, SR_AMB, peak_db=-9.0)


def main():
    build_sword_sfx()
    build_gameplay_sfx()
    build_monster_sfx()
    build_ambience_loops()
    sfx_cnt = len([f for f in os.listdir(SFX_DIR) if f.endswith(".wav")])
    mob_cnt = len([f for f in os.listdir(MOB_DIR) if f.endswith(".wav")])
    amb_cnt = len([f for f in os.listdir(AMB_DIR) if f.endswith(".wav")])
    print(f"DONE_SFX_PACK sfx={sfx_cnt} monsters={mob_cnt} ambience={amb_cnt}")


if __name__ == "__main__":
    main()
