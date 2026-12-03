"""Sinh âm thanh thủ tục cho StickFigure (GS-04) — chỉ numpy + thư viện chuẩn.

    python -I Tools/Audio/sfx_gen.py            # sinh WAV + .meta + Resources/AudioLibrary.asset, in bảng kiểm
    python -I Tools/Audio/sfx_gen.py --check    # chỉ kiểm file đã có

Phong cách: retro-action "punchy" — sóng vuông / tam giác / nhiễu lọc, đường bao nhanh, cao độ quét.
22050 Hz mono 16-bit. Mỗi âm có seed riêng => chạy lại ra đúng file cũ. GUID trong .meta được GIỮ nếu file .meta đã có
(AudioLibrary.asset tham chiếu theo GUID). Kiểm tự động: độ dài, đỉnh < -1 dBFS, DC offset, chỗ nối vòng lặp (nhạc + fire_loop).
"""
import math
import os
import re
import sys
import uuid
import wave

import numpy as np

SR = 22050
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SFX_DIR = os.path.join(ROOT, "Assets", "_GamePlay", "Audio", "Sfx")
MUSIC_DIR = os.path.join(ROOT, "Assets", "_GamePlay", "Audio", "Music")
LIB_ASSET = os.path.join(ROOT, "Assets", "Resources", "AudioLibrary.asset")
LIB_SCRIPT_META = os.path.join(ROOT, "Assets", "_GamePlay", "Scripts", "Audio", "AudioLibrarySO.cs.meta")


# ------------------------------------------------------------------ primitives

def t_axis(dur):
    return np.arange(int(dur * SR)) / SR


def phase_of(freq):
    """Pha tích phân từ mảng tần số tức thời (Hz)."""
    return 2 * np.pi * np.cumsum(freq) / SR


def sweep(f0, f1, dur, curve="exp"):
    n = int(dur * SR)
    k = np.linspace(0, 1, n, endpoint=False)
    if curve == "exp" and f0 > 0 and f1 > 0:
        return f0 * (f1 / f0) ** k
    return f0 + (f1 - f0) * k


def sine(freq):
    return np.sin(phase_of(freq))


def square(freq, duty=0.5):
    ph = (np.cumsum(freq) / SR) % 1.0
    return np.where(ph < duty, 1.0, -1.0)


def triangle(freq):
    ph = (np.cumsum(freq) / SR) % 1.0
    return 4 * np.abs(ph - 0.5) - 1


def saw(freq):
    ph = (np.cumsum(freq) / SR) % 1.0
    return 2 * ph - 1


def noise(n, rng):
    return rng.uniform(-1, 1, n)


def lowpass(x, cutoff):
    """1-pole lowpass; cutoff có thể là mảng (Hz) để quét."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    a = 1 - np.exp(-2 * np.pi * cutoff / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def bandpass(x, lo, hi):
    return lowpass(highpass(x, lo), hi)


def env_exp(n, decay):
    """Suy giảm mũ: decay = thời gian (s) giảm còn ~1/e."""
    return np.exp(-np.arange(n) / SR / decay)


def env_ad(n, attack, decay_shape=1.0):
    """Lên tuyến tính trong attack (s), xuống tới 0 ở cuối."""
    out = np.ones(n)
    a = max(1, int(attack * SR))
    a = min(a, n)
    out[:a] = np.linspace(0, 1, a)
    rest = n - a
    if rest > 0:
        out[a:] = np.linspace(1, 0, rest) ** decay_shape
    return out


def pad(x, n):
    if len(x) >= n:
        return x[:n]
    return np.concatenate([x, np.zeros(n - len(x))])


def mix(*parts):
    n = max(len(p) for p in parts)
    return sum(pad(p, n) for p in parts)


def at(x, offset_s, total_n):
    out = np.zeros(total_n)
    o = int(offset_s * SR)
    if o >= total_n:
        return out
    seg = x[: total_n - o]
    out[o:o + len(seg)] = seg
    return out


def drive(x, amount):
    return np.tanh(x * amount) / np.tanh(amount)


def fade_edges(x, fin=0.002, fout=0.01):
    n = len(x)
    a = min(n, int(fin * SR))
    b = min(n, int(fout * SR))
    if a > 0:
        x[:a] *= np.linspace(0, 1, a)
    if b > 0:
        x[-b:] *= np.linspace(1, 0, b)
    return x


def finish(x, peak_db, fade=True):
    x = x - np.mean(x)
    if fade:
        x = fade_edges(x)
    peak = np.max(np.abs(x))
    if peak > 0:
        x = x * (10 ** (peak_db / 20) / peak)
    return x


def note_hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


# ------------------------------------------------------------------ building blocks

def whoosh(dur, f_from, f_to, rng, q=0.6, attack=0.35):
    n = int(dur * SR)
    nz = noise(n, rng)
    center = sweep(f_from, f_to, dur)
    y = bandpass(nz, center * q, center / q)
    return y * env_ad(n, dur * attack, 1.6)


def thump(f0, f1, dur, decay):
    f = sweep(f0, f1, dur)
    return sine(f) * env_exp(len(f), decay)


def click(dur, rng, cutoff=4000):
    n = int(dur * SR)
    return highpass(noise(n, rng), cutoff) * env_exp(n, dur / 4)


def metal(partials, dur, decay, rng, detune=0.0):
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = np.zeros(n)
    for i, (f, amp) in enumerate(partials):
        ff = f * (1 + detune * rng.uniform(-1, 1))
        y += amp * np.sin(2 * np.pi * ff * t + rng.uniform(0, 6.28)) * np.exp(-t / (decay * (1 - 0.12 * i)))
    return y


def arp(notes, step, dur_each, wave_fn=square, decay=0.08, duty=0.5):
    total = int((step * (len(notes) - 1) + dur_each) * SR)
    out = np.zeros(total)
    for i, m in enumerate(notes):
        n = int(dur_each * SR)
        f = np.full(n, note_hz(m))
        tone = wave_fn(f) if wave_fn is not square else square(f, duty)
        out += at(tone * env_exp(n, decay), i * step, total)
    return out


# ------------------------------------------------------------------ SFX definitions
# Mỗi hàm nhận rng, trả mảng float chưa chuẩn hoá. Bảng SFX: tên -> (hàm, đỉnh dBFS)

def s_jump(r):
    f = sweep(260, 720, 0.13)
    return square(f, 0.25) * env_ad(len(f), 0.005, 1.5) * 0.6 + whoosh(0.13, 900, 2500, r) * 0.4


def s_land(r):
    n = int(0.16 * SR)
    return thump(130, 45, 0.16, 0.05) + lowpass(noise(n, r), 900) * env_exp(n, 0.03) * 1.2


def s_dash(r):
    y = whoosh(0.24, 3200, 700, r, q=0.5, attack=0.15)
    f = sweep(500, 180, 0.24)
    return y * 1.3 + square(f, 0.3) * env_exp(len(f), 0.04) * 0.15


def s_slide(r):
    n = int(0.32 * SR)
    nz = lowpass(noise(n, r), 1800)
    am = 0.6 + 0.4 * np.sign(np.sin(2 * np.pi * 38 * np.arange(n) / SR + r.uniform(0, 6)))
    return highpass(nz, 200) * am * env_ad(n, 0.03, 1.2)


def s_footstep(r):
    n = int(0.07 * SR)
    return thump(110, 60, 0.07, 0.015) * 0.8 + bandpass(noise(n, r), 300, 2500) * env_exp(n, 0.012)


def make_sword(variant):
    def fn(r):
        f0, f1, dur = [(2800, 600, 0.17), (3400, 800, 0.15), (2300, 500, 0.2)][variant]
        y = whoosh(dur, f0, f1, r, q=0.45, attack=0.25)
        ring = metal([(2600 + 300 * variant, 0.3), (4100, 0.15)], dur, 0.05, r)
        return y + ring * 0.25
    return fn


def s_punch_swing(r):
    return whoosh(0.12, 1600, 450, r, q=0.5, attack=0.3)


def s_kick(r):
    return mix(whoosh(0.14, 1300, 350, r, q=0.5, attack=0.3), at(thump(160, 70, 0.1, 0.03), 0.05, int(0.16 * SR)) * 0.9)


def s_hit_flesh(r):
    n = int(0.16 * SR)
    body = thump(170, 55, 0.16, 0.04)
    crunch = bandpass(noise(n, r), 400, 3500) * env_exp(n, 0.025)
    return drive(body * 1.0 + crunch * 0.9, 2.2)


def s_hit_crit(r):
    base = s_hit_flesh(r)
    n = int(0.38 * SR)
    ping = metal([(1760, 0.6), (2640, 0.4), (3960, 0.25)], 0.38, 0.09, r)
    return mix(base * 1.1, ping * 0.45, thump(90, 40, 0.3, 0.09) * 0.6)


def s_hit_block(r):
    n = int(0.36 * SR)
    clang = metal([(620, 0.7), (1340, 0.6), (2210, 0.45), (3170, 0.3)], 0.36, 0.08, r, detune=0.01)
    return mix(clang, click(0.02, r, 2500) * 0.8)


def s_bow_draw(r):
    dur = 0.45
    n = int(dur * SR)
    f = sweep(90, 160, dur, "lin") * (1 + 0.04 * np.sin(2 * np.pi * 23 * np.arange(n) / SR))
    creak = bandpass(saw(f), 300, 2500)
    grit = bandpass(noise(n, r), 1500, 5000) * 0.25
    return (creak + grit) * env_ad(n, 0.12, 0.8) * (0.7 + 0.3 * np.abs(np.sin(2 * np.pi * 11 * np.arange(n) / SR)))


def s_bow_full(r):
    n = int(0.42 * SR)
    t = np.arange(n) / SR
    shimmer = 1 + 0.15 * np.sin(2 * np.pi * 18 * t)
    tone = (np.sin(2 * np.pi * 1318.5 * t) + 0.6 * np.sin(2 * np.pi * 1975.5 * t) + 0.3 * np.sin(2 * np.pi * 2637 * t))
    return tone * shimmer * env_exp(n, 0.12) * env_ad(n, 0.004, 0.5)


def s_bow_release(r):
    dur = 0.28
    n = int(dur * SR)
    # dây bật: Karplus-Strong ngắn
    period = int(SR / 147)
    buf = r.uniform(-1, 1, period)
    out = np.zeros(n)
    for i in range(n):
        out[i] = buf[i % period]
        buf[i % period] = 0.5 * (buf[i % period] + buf[(i + 1) % period]) * 0.993
    return mix(out * 0.9, whoosh(0.2, 3000, 1200, r, q=0.5, attack=0.1) * 0.6)


def s_arrow_hit_wall(r):
    n = int(0.1 * SR)
    return mix(click(0.03, r, 2000), thump(600, 300, 0.1, 0.015) * 0.5, bandpass(noise(n, r), 800, 4000) * env_exp(n, 0.02) * 0.5)


def s_arrow_stick(r):
    dur = 0.32
    n = int(dur * SR)
    t = np.arange(n) / SR
    thunk = thump(420, 220, dur, 0.03)
    boing = np.sin(2 * np.pi * (180 + 25 * np.sin(2 * np.pi * 28 * t)) * t) * np.exp(-t / 0.09) * 0.35
    return mix(thunk + boing, click(0.015, r, 1500) * 0.6)


def s_enemy_death(r):
    f = sweep(420, 70, 0.48)
    tone = square(f, 0.4) * env_ad(len(f), 0.01, 1.3)
    n = len(f)
    return tone * 0.6 + lowpass(noise(n, r), sweep(3000, 300, 0.48)) * env_exp(n, 0.15) * 0.6


def s_player_hurt(r):
    f = sweep(520, 240, 0.2)
    n = len(f)
    return drive(square(f, 0.3) * env_exp(n, 0.07) + bandpass(noise(n, r), 600, 3000) * env_exp(n, 0.03) * 0.6, 1.8)


def s_player_death(r):
    notes = [67, 63, 60, 55, 48]
    y = arp(notes, 0.14, 0.3, square, decay=0.12, duty=0.5)
    n = len(y)
    return y * 0.7 + lowpass(noise(n, r), 1200) * env_exp(n, 0.25) * 0.25


def s_explosion(r):
    dur = 0.95
    n = int(dur * SR)
    nz = lowpass(noise(n, r), sweep(5000, 250, dur))
    boom = thump(75, 28, dur, 0.25)
    crackle = (r.uniform(0, 1, n) > 0.995) * r.uniform(-1, 1, n) * env_exp(n, 0.25)
    return drive(nz * env_exp(n, 0.22) * 1.2 + boom * 1.1 + lowpass(crackle, 3000) * 2.5, 2.0)


def s_bomb_throw(r):
    n = int(0.25 * SR)
    hiss = highpass(noise(n, r), 4000) * 0.15 * env_ad(n, 0.02, 1.0)
    return whoosh(0.25, 700, 1800, r, q=0.55, attack=0.6) + hiss


def s_fire_loop(r):
    # vòng lặp liền: sinh dài hơn rồi gập phần đuôi đè lên đầu (crossfade) => mẫu cuối nối mượt mẫu đầu
    dur, xf = 2.0, 0.25
    n, m = int(dur * SR), int(xf * SR)
    total = n + m
    roar = lowpass(noise(total, r), 700) * 0.8
    crackle = lowpass((r.uniform(0, 1, total) > 0.992) * r.uniform(-1, 1, total), 4500) * 4.0
    y = roar + crackle
    out = y[:n].copy()
    w = np.linspace(0, 1, m)
    out[:m] = y[:m] * w + y[n:n + m] * (1 - w)
    return out


def s_spike(r):
    n = int(0.22 * SR)
    sching = bandpass(noise(n, r), 2500, 8000) * env_exp(n, 0.05)
    tone = metal([(1900, 0.5), (2900, 0.35)], 0.22, 0.06, r)
    return mix(sching + tone * 0.5, thump(200, 90, 0.08, 0.02) * 0.5)


def s_pendulum(r):
    return whoosh(0.5, 380, 950, r, q=0.6, attack=0.5) * 1.2 + whoosh(0.5, 900, 380, r, q=0.7, attack=0.5) * 0.4


def s_crate_break(r):
    total = int(0.4 * SR)
    y = thump(140, 60, 0.15, 0.04) * 0.8
    out = at(y, 0, total)
    for k in range(6):
        off = r.uniform(0, 0.22)
        m = int(r.uniform(0.03, 0.07) * SR)
        burst = bandpass(noise(m, r), r.uniform(300, 700), r.uniform(1500, 3500)) * env_exp(m, 0.012)
        out += at(burst * r.uniform(0.5, 1.0), off, total)
    return drive(out, 1.6)


def s_pot_break(r):
    total = int(0.45 * SR)
    out = at(click(0.03, r, 1200), 0, total)
    for k in range(9):
        off = r.uniform(0, 0.25)
        f = r.uniform(2200, 5200)
        out += at(metal([(f, 1.0), (f * 1.47, 0.5)], 0.12, 0.025, r) * r.uniform(0.3, 0.8), off, total)
    out += at(bandpass(noise(int(0.2 * SR), r), 2000, 8000) * env_exp(int(0.2 * SR), 0.05) * 0.5, 0, total)
    return out


def s_pickup_health(r):
    return mix(arp([72, 76, 79, 84], 0.06, 0.16, triangle, decay=0.08), arp([84, 88, 91, 96], 0.06, 0.12, square, decay=0.04, duty=0.25) * 0.15)


def s_checkpoint(r):
    dur = 1.1
    n = int(dur * SR)
    t = np.arange(n) / SR
    chord = sum(np.sin(2 * np.pi * note_hz(m) * t) for m in (60, 64, 67, 72)) / 4
    swell = env_ad(n, 0.25, 1.4)
    sparkle = arp([84, 88, 91, 96, 100], 0.09, 0.2, triangle, decay=0.07)
    return chord * swell * 0.9 + at(sparkle, 0.2, n) * 0.5


def s_gate_open(r):
    dur = 0.95
    n = int(dur * SR)
    t = np.arange(n) / SR
    rumble = lowpass(noise(n, r), 180) * 2.5 * env_ad(n, 0.1, 1.0)
    rattle = bandpass(noise(n, r), 1200, 4000) * (np.sin(2 * np.pi * 14 * t) > 0.3) * 0.35 * env_ad(n, 0.05, 1.0)
    clank_end = at(metal([(420, 0.8), (980, 0.5), (1650, 0.3)], 0.3, 0.07, r), 0.8, n)
    return rumble + rattle + clank_end * 0.8


def s_boss_roar(r):
    dur = 1.4
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = sweep(95, 55, dur) * (1 + 0.06 * np.sin(2 * np.pi * 7 * t))
    src = saw(f) + 0.5 * square(f * 1.01, 0.3)
    formant = bandpass(src, 250, 1100) * 1.5 + bandpass(src, 1400, 2600) * 0.4
    breath = bandpass(noise(n, r), 300, 2500) * 0.5
    return drive((formant + breath) * env_ad(n, 0.15, 1.2), 2.5)


def s_ui_click(r):
    f = np.full(int(0.035 * SR), 2000.0)
    return square(f, 0.5) * env_exp(len(f), 0.008)


def s_slam_impact(r):
    dur = 0.65
    n = int(dur * SR)
    boom = thump(110, 32, dur, 0.16) * 1.4
    crunch = bandpass(noise(n, r), 200, 2500) * env_exp(n, 0.06)
    debris = lowpass(noise(n, r), sweep(3000, 400, dur)) * env_exp(n, 0.2) * 0.5
    return drive(boom + crunch + debris, 2.4)


def s_special_whoosh(r):
    y = whoosh(0.3, 3800, 500, r, q=0.4, attack=0.2) * 1.3
    f = sweep(900, 200, 0.3)
    return y + saw(f) * env_exp(len(f), 0.06) * 0.12


# tên file -> (hàm, đỉnh dBFS). Đỉnh khác nhau = cân âm lượng giữa các âm (bước chân nhỏ, nổ to).
SFX = {
    "jump": (s_jump, -6), "land": (s_land, -5), "dash": (s_dash, -5), "slide": (s_slide, -7),
    "footstep": (s_footstep, -12),
    "sword_swing_1": (make_sword(0), -5), "sword_swing_2": (make_sword(1), -5), "sword_swing_3": (make_sword(2), -5),
    "punch_swing": (s_punch_swing, -6), "kick": (s_kick, -5),
    "hit_flesh": (s_hit_flesh, -3), "hit_crit": (s_hit_crit, -1.5), "hit_block": (s_hit_block, -3),
    "bow_draw": (s_bow_draw, -9), "bow_full": (s_bow_full, -6), "bow_release": (s_bow_release, -4),
    "arrow_hit_wall": (s_arrow_hit_wall, -7), "arrow_stick": (s_arrow_stick, -5),
    "enemy_death": (s_enemy_death, -4), "player_hurt": (s_player_hurt, -3), "player_death": (s_player_death, -3),
    "explosion": (s_explosion, -1.5), "bomb_throw": (s_bomb_throw, -6), "fire_loop": (s_fire_loop, -10),
    "spike": (s_spike, -5), "pendulum_whoosh": (s_pendulum, -6),
    "crate_break": (s_crate_break, -3), "pot_break": (s_pot_break, -4),
    "pickup_health": (s_pickup_health, -5), "checkpoint": (s_checkpoint, -4), "gate_open": (s_gate_open, -4),
    "boss_roar": (s_boss_roar, -2), "ui_click": (s_ui_click, -10),
    "slam_impact": (s_slam_impact, -1.5), "special_whoosh": (s_special_whoosh, -4),
}
LOOPING = {"fire_loop"}


# ------------------------------------------------------------------ music

def kick_drum(r):
    return thump(150, 45, 0.18, 0.06)


def snare_drum(r):
    n = int(0.16 * SR)
    return bandpass(noise(n, r), 900, 6000) * env_exp(n, 0.04) + thump(220, 160, 0.16, 0.03) * 0.4


def hat(r, open_=False):
    n = int((0.12 if open_ else 0.04) * SR)
    return highpass(noise(n, r), 6000) * env_exp(n, 0.04 if open_ else 0.01)


def render_loop(length_n, events):
    """events: list (start_sample, array). Phần tràn qua cuối được gập về đầu => vòng lặp liền mạch."""
    buf = np.zeros(length_n * 2)
    for s, x in events:
        s = s % length_n
        buf[s:s + len(x)] += x[: len(buf) - s]
    out = buf[:length_n] + buf[length_n:]
    return out


def tone(midi, dur, kind, decay=None, duty=0.5, vib=0.0):
    n = int(dur * SR)
    f = np.full(n, note_hz(midi))
    if vib:
        f = f * (1 + vib * np.sin(2 * np.pi * 5.5 * np.arange(n) / SR))
    if kind == "square":
        w = square(f, duty)
    elif kind == "tri":
        w = triangle(f)
    else:
        w = saw(f)
    e = env_exp(n, decay) if decay else env_ad(n, 0.005, 0.6)
    return w * e * fade_edges(np.ones(n), 0.002, 0.01)


def music_level():
    bpm, bars = 120, 16
    beat = int(SR * 60 / bpm)            # 11025 mẫu, chia hết
    step = beat // 2                     # nốt 1/8
    L = beat * 4 * bars
    r = np.random.default_rng(101)
    ev = []
    # A thứ: Am F C G (mỗi hợp âm 1 ô nhịp), lặp 4 lần
    prog = [(57, [57, 60, 64]), (53, [53, 57, 60]), (48, [48, 52, 55]), (55, [55, 59, 62])]
    scale = [57, 60, 62, 64, 67, 69, 72, 74, 76]
    motif_a = [0, 2, 3, 4, 3, 2, 1, 2]
    motif_b = [4, 5, 7, 5, 4, 3, 2, 0]
    for bar in range(bars):
        root, chord = prog[bar % 4]
        b0 = bar * beat * 4
        for k in range(8):  # bass 1/8 nốt gốc / quãng 8
            m = root - 12 + (12 if k % 2 else 0)
            ev.append((b0 + k * step, tone(m, step / SR * 0.9, "tri") * 0.55))
        for k in range(4):  # trống
            ev.append((b0 + k * beat + step, hat(r) * 0.25))
            if k in (0, 2):
                ev.append((b0 + k * beat, kick_drum(r) * 0.9))
            else:
                ev.append((b0 + k * beat, snare_drum(r) * 0.55))
        if bar % 4 == 3:
            ev.append((b0 + 3 * beat + step, kick_drum(r) * 0.6))
        # arpeggio nền (vuông 12.5%) ở nửa sau
        if bar >= 4:
            for k in range(8):
                m = chord[k % 3] + 12
                ev.append((b0 + k * step, tone(m, 0.09, "square", decay=0.04, duty=0.125) * 0.12))
        # giai điệu: motif theo ô nhịp, ô 8 / 16 nghỉ để thở
        if bar % 8 != 7:
            motif = motif_a if (bar // 2) % 2 == 0 else motif_b
            shift = [0, -1, 1, 0][bar % 4]
            for k, deg in enumerate(motif):
                if k % 4 == 3 and bar % 2 == 1:
                    continue
                m = scale[max(0, min(len(scale) - 1, deg + shift + 1))]
                ev.append((b0 + k * step, tone(m, step / SR * 0.95, "square", decay=0.12, duty=0.25, vib=0.004) * 0.22))
    return render_loop(L, ev)


def music_boss():
    bpm, bars = 140, 18
    beat = int(SR * 60 / bpm)            # 9450 mẫu, chia hết
    step = beat // 2
    L = beat * 4 * bars
    r = np.random.default_rng(202)
    ev = []
    # E Phrygian dồn dập: E E F E | G F E D
    roots = [40, 40, 41, 40, 43, 41, 40, 38]
    lead_scale = [64, 65, 67, 69, 71, 72, 74, 76]
    riff = [0, 0, 1, 0, 3, 2, 1, 0, 4, 3, 1, 0, 5, 4, 1, 1]
    for bar in range(bars):
        b0 = bar * beat * 4
        root = roots[bar % 8]
        for k in range(8):
            m = root + (12 if k in (3, 6) else 0)
            ev.append((b0 + k * step, tone(m, step / SR * 0.8, "saw", decay=0.07) * 0.35))
        for k in range(8):  # kick 1/8 ở phách mạnh, snare 2-4, hat 1/8
            ev.append((b0 + k * step, hat(r, open_=(k == 7)) * 0.2))
        for k in range(4):
            ev.append((b0 + k * beat, kick_drum(r) * 0.9))
            if k % 2 == 1:
                ev.append((b0 + k * beat, snare_drum(r) * 0.6))
        ev.append((b0 + 3 * beat + step, kick_drum(r) * 0.6))
        if bar >= 2:
            for k in range(8):
                idx = riff[(bar % 2) * 8 + k]
                m = lead_scale[idx] + (0 if bar % 4 < 2 else 12) - 12
                ev.append((b0 + k * step, tone(m, step / SR * 0.9, "square", decay=0.09, duty=0.5) * 0.17))
        if bar % 4 == 3:  # hồi trống cuối mỗi 4 ô
            for k in range(4):
                ev.append((b0 + 3 * beat + k * (step // 2), snare_drum(r) * 0.35))
    return render_loop(L, ev)


MUSIC = {"bgm_level": music_level, "bgm_boss": music_boss}


# ------------------------------------------------------------------ IO + meta

def write_wav(path, x):
    pcm = np.clip(np.round(x * 32767), -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def read_wav(path):
    with wave.open(path, "rb") as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2 and w.getframerate() == SR, path
        data = np.frombuffer(w.readframes(w.getnframes()), dtype="<i2").astype(float) / 32768
    return data


def existing_guid(meta_path):
    if not os.path.exists(meta_path):
        return None
    m = re.search(r"^guid:\s*([0-9a-f]{32})", open(meta_path, encoding="utf-8").read(), re.M)
    return m.group(1) if m else None


AUDIO_META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 7
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: {quality}
    conversionMode: 0
    preloadAudioData: {preload}
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 1
  loadInBackground: {background}
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""

ASSET_META = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def write_text(path, text):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def ensure_meta(path, template, **kw):
    meta = path + ".meta"
    guid = existing_guid(meta) or uuid.uuid4().hex
    write_text(meta, template.format(guid=guid, **kw))
    return guid


def ensure_folder(path):
    os.makedirs(path, exist_ok=True)
    if not os.path.exists(path + ".meta"):
        ensure_meta(path, FOLDER_META)


# ------------------------------------------------------------------ library asset
# SfxId (số) -> (danh sách file, volume, pitchJitter, minInterval). Khớp enum SfxId.cs.
LIBRARY = [
    (1, ["jump"], 0.8, 0.06, 0.05), (2, ["land"], 0.8, 0.08, 0.08), (3, ["dash"], 0.85, 0.05, 0.08),
    (4, ["slide"], 0.8, 0.05, 0.1), (5, ["footstep"], 0.6, 0.12, 0.12),
    (6, ["sword_swing_1", "sword_swing_2", "sword_swing_3"], 0.85, 0.06, 0.05),
    (7, ["punch_swing"], 0.8, 0.08, 0.05), (8, ["kick"], 0.85, 0.06, 0.05),
    (9, ["hit_flesh"], 0.9, 0.1, 0.04), (10, ["hit_crit"], 1.0, 0.04, 0.06), (11, ["hit_block"], 0.85, 0.05, 0.06),
    (12, ["bow_draw"], 0.7, 0.03, 0.15), (13, ["bow_full"], 0.75, 0.0, 0.2), (14, ["bow_release"], 0.85, 0.06, 0.05),
    (15, ["arrow_hit_wall"], 0.7, 0.1, 0.05), (16, ["arrow_stick"], 0.8, 0.06, 0.05),
    (17, ["enemy_death"], 0.85, 0.08, 0.08), (18, ["player_hurt"], 0.9, 0.05, 0.12), (19, ["player_death"], 1.0, 0.0, 0.5),
    (20, ["explosion"], 1.0, 0.06, 0.08), (21, ["bomb_throw"], 0.75, 0.08, 0.1), (22, ["fire_loop"], 0.6, 0.05, 0.3),
    (23, ["spike"], 0.7, 0.08, 0.15), (24, ["pendulum_whoosh"], 0.6, 0.06, 0.25),
    (25, ["crate_break"], 0.9, 0.08, 0.06), (26, ["pot_break"], 0.85, 0.08, 0.06),
    (27, ["pickup_health"], 0.8, 0.0, 0.1), (28, ["checkpoint"], 0.9, 0.0, 0.5), (29, ["gate_open"], 0.9, 0.0, 0.5),
    (30, ["boss_roar"], 1.0, 0.03, 1.0), (31, ["ui_click"], 0.7, 0.04, 0.03),
    (32, ["slam_impact"], 1.0, 0.04, 0.1), (33, ["special_whoosh"], 0.85, 0.05, 0.06),
]
MUSIC_LIBRARY = [(1, "bgm_level", 0.45), (2, "bgm_boss", 0.5)]


def write_library(guids):
    script_guid = existing_guid(LIB_SCRIPT_META)
    if script_guid is None:
        raise SystemExit("Thiếu " + LIB_SCRIPT_META)
    lines = [
        "%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
        "  m_ObjectHideFlags: 0", "  m_CorrespondingSourceObject: {fileID: 0}", "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}", "  m_GameObject: {fileID: 0}", "  m_Enabled: 1", "  m_EditorHideFlags: 0",
        "  m_Script: {fileID: 11500000, guid: %s, type: 3}" % script_guid,
        "  m_Name: AudioLibrary", "  m_EditorClassIdentifier: ", "  sfx:",
    ]
    for sid, files, vol, jit, gap in LIBRARY:
        lines.append("  - id: %d" % sid)
        lines.append("    clips:")
        for f in files:
            lines.append("    - {fileID: 8300000, guid: %s, type: 3}" % guids[f])
        lines += ["    volume: %g" % vol, "    pitchJitter: %g" % jit, "    minInterval: %g" % gap]
    lines.append("  music:")
    for mid, f, vol in MUSIC_LIBRARY:
        lines += ["  - id: %d" % mid, "    clip: {fileID: 8300000, guid: %s, type: 3}" % guids[f], "    volume: %g" % vol]
    lines.append("  musicCrossfade: 0.8")
    os.makedirs(os.path.dirname(LIB_ASSET), exist_ok=True)
    write_text(LIB_ASSET, "\n".join(lines) + "\n")
    ensure_meta(LIB_ASSET, ASSET_META)


# ------------------------------------------------------------------ checks

def check(name, x, loop):
    dur = len(x) / SR
    peak = np.max(np.abs(x))
    peak_db = 20 * math.log10(peak) if peak > 0 else -999
    dc = float(np.mean(x))
    ok = peak_db < -1.0 and abs(dc) < 0.005 and dur > 0.02
    seam = ""
    if loop:
        # bước nhảy ở chỗ nối so với bước nhảy lớn nhất bên trong (p99) — liền mạch khi không vượt mức thường gặp
        jump = abs(x[0] - x[-1])
        p99 = float(np.percentile(np.abs(np.diff(x)), 99))
        seam_ok = jump <= max(p99, 1e-4)
        seam = "seam %.4f/p99 %.4f %s" % (jump, p99, "ok" if seam_ok else "BAD")
        ok = ok and seam_ok
    else:
        tail = np.max(np.abs(x[-int(0.003 * SR):]))
        seam = "tail %.4f" % tail
        ok = ok and tail < 0.05
    return ok, "%-18s %6.2fs  peak %6.2f dBFS  dc %+.5f  %s  %s" % (name, dur, peak_db, dc, seam, "OK" if ok else "FAIL")


def main():
    only_check = "--check" in sys.argv
    for d in (os.path.dirname(SFX_DIR), SFX_DIR, MUSIC_DIR):
        ensure_folder(d)
    guids = {}
    results = []
    for name, (fn, peak_db) in SFX.items():
        path = os.path.join(SFX_DIR, name + ".wav")
        if not only_check:
            rng = np.random.default_rng(abs(hash_name(name)))
            x = finish(fn(rng), peak_db, fade=name not in LOOPING)
            write_wav(path, x)
        guids[name] = ensure_meta(path, AUDIO_META, load=0, quality=1, preload=1, background=0)
        results.append(check(name, read_wav(path), name in LOOPING))
    for name, fn in MUSIC.items():
        path = os.path.join(MUSIC_DIR, name + ".wav")
        if not only_check:
            x = finish(fn(), -3.0, fade=False)
            write_wav(path, x)
        guids[name] = ensure_meta(path, AUDIO_META, load=1, quality=0.7, preload=1, background=1)
        results.append(check(name, read_wav(path), True))
    write_library(guids)
    bad = 0
    for ok, line in results:
        print(line)
        bad += not ok
    print("%d files, %d FAIL" % (len(results), bad))
    return 1 if bad else 0


def hash_name(s):
    h = 2166136261
    for ch in s.encode():
        h = ((h ^ ch) * 16777619) & 0xFFFFFFFF
    return h


if __name__ == "__main__":
    sys.exit(main())
