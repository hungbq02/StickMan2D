"""Âm thanh thủ tục cho StickFigure (GS-04) — chỉ numpy + thư viện chuẩn: 2 vòng nhạc nền + vòng lặp lửa (fire_loop).
Các SFX khác là bản thu thật CC0: Tools/Audio/sfx_import.py (script này gọi nó cuối cùng để ghi lại AudioLibrary.asset).

    python -I Tools/Audio/sfx_gen.py            # sinh WAV + .meta, rồi chạy sfx_import, in bảng kiểm
    python -I Tools/Audio/sfx_gen.py --check    # chỉ kiểm file đã có (sfx_import vẫn dựng lại SFX thu thật)

22050 Hz mono 16-bit. Mỗi âm có seed riêng => chạy lại ra đúng file cũ. GUID trong .meta được GIỮ nếu file .meta đã có
(AudioLibrary.asset tham chiếu theo GUID). Kiểm tự động: độ dài, đỉnh < -1 dBFS, DC offset, chỗ nối vòng lặp.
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

def thump(f0, f1, dur, decay):
    f = sweep(f0, f1, dur)
    return sine(f) * env_exp(len(f), decay)


# ------------------------------------------------------------------ SFX definitions
# Mỗi hàm nhận rng, trả mảng float chưa chuẩn hoá. Bảng SFX: tên -> (hàm, đỉnh dBFS)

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


# SFX còn sinh thủ tục (vòng lặp lửa); các SFX khác là bản thu thật — Tools/Audio/sfx_import.py.
SFX = {"fire_loop": (s_fire_loop, -10)}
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
# MusicId -> (file, volume). Bảng SFX + ghi AudioLibrary.asset: sfx_import.py.
MUSIC_LIBRARY = [(1, "bgm_level", 0.45), (2, "bgm_boss", 0.5)]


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
    bad = 0
    for ok, line in results:
        print(line)
        bad += not ok
    print("%d files, %d FAIL" % (len(results), bad))
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import sfx_import  # ghi lại AudioLibrary (cần GUID nhạc / fire_loop vừa sinh)
    return (1 if bad else 0) or sfx_import.main()


def hash_name(s):
    h = 2166136261
    for ch in s.encode():
        h = ((h ^ ch) * 16777619) & 0xFFFFFFFF
    return h


if __name__ == "__main__":
    sys.exit(main())
