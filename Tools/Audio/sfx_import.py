"""SFX thu thật (CC0) cho StickFigure — thay bộ SFX tổng hợp kiểu 8-bit của GS-04.

    python -I -B -X utf8 Tools/Audio/sfx_import.py          # dựng WAV + .meta + Resources/AudioLibrary.asset, in bảng kiểm

Nguồn: Tools/Audio/sources/*.wav (mono 44.1 kHz, đã chọn lọc từ các bộ CC0 — xem Tools/Audio/sources/CREDITS.md).
Mỗi clip = 1..n lớp (file nguồn, dB, lệch giờ, tốc độ phát = cao độ, lọc trầm), rồi: cắt lặng đầu / đuôi, cắt độ dài,
fade, cân độ to theo RMS mục tiêu (đỉnh tối đa -1 dBFS). Mỗi mã nhiều biến thể => AudioService chọn ngẫu nhiên, đỡ lặp tai.
fire_loop + nhạc vẫn do sfx_gen.py sinh (script này chỉ đọc GUID của chúng để ghi AudioLibrary).
GUID trong .meta được giữ nếu file đã có.
"""
import math
import os
import sys
import wave

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sfx_gen as G  # noqa: E402  (đường dẫn, mẫu .meta, ghi .meta giữ GUID)

SR = 44100
SRC_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sources")


def L(src, db=0.0, at=0.0, rate=1.0, lp=None, hp=None, cut=None):
    """1 lớp: rate > 1 = nhanh + cao hơn; lp / hp = lọc (Hz); cut = giữ tối đa (s) của nguồn sau khi cắt lặng đầu."""
    return dict(src=src, db=db, at=at, rate=rate, lp=lp, hp=hp, cut=cut)


# tên file -> (danh sách biến thể [mỗi biến thể = list lớp], RMS mục tiêu dBFS, độ dài tối đa s)
# RMS mục tiêu = cân âm lượng giữa các âm (bước chân nhỏ, đòn nặng / nổ to); volume trong LIBRARY tinh chỉnh thêm.
def variants(*names, **kw):
    return [[L(n, **kw)] for n in names]


SFX = {
    "jump": (variants("k_cloth1", "k_cloth2", "k_cloth3", rate=1.1), -27, 0.35),
    "land": ([[L("k_dropLeather"), L("k_footstep08", -4)], [L("k_dropLeather", rate=0.9), L("k_footstep01", -4)],
              [L("k_footstep03", -2, rate=0.85), L("k_cloth2", -6)]], -22, 0.35),
    "dash": ([[L("b_air_03", rate=0.8), L("r_cloth-heavy", -6)], [L("b_air_03", rate=0.7), L("r_cloth", -6)]], -20, 0.4),
    "slide": (variants("b_stones_02", "b_stones_03", cut=0.45), -25, 0.45),
    "footstep": (variants(*["k_footstep0%d" % i for i in range(10)]), -30, 0.25),
    # whoosh ngắn + tiếng "xoẹt" kim loại nhỏ phía sau cho ra chất kiếm
    "sword_swing": ([[L("r_swing"), L("k_knifeSlice", -12, at=0.02)], [L("r_swing2"), L("k_knifeSlice2", -12, at=0.02)],
                     [L("r_swing3"), L("k_knifeSlice", -12, at=0.02, rate=1.1)], [L("r_swing", rate=0.9), L("k_cloth2", -8)],
                     [L("r_swing3", rate=1.1), L("k_knifeSlice2", -12, at=0.02, rate=0.9)]], -18, 0.3),
    "punch_swing": (variants("k_cloth2", "k_cloth3", "r_cloth", rate=1.25), -23, 0.25),
    "kick": (variants("r_cloth-heavy", "r_cloth", rate=1.05), -21, 0.3),
    "hit_flesh": (variants(*["nu_hit%d" % i for i in range(26, 33)], cut=0.32), -15, 0.32),
    "hit_crit": ([[L("nu_hit%d" % i, cut=0.42)] for i in (19, 20, 21, 22, 33, 34)], -12, 0.42),
    "hit_block": ([[L("b_metal_hit_01", cut=0.35), L("nu_hit13", -8)], [L("a_metal_01", cut=0.35), L("nu_hit16", -8)],
                   [L("a_metal_03", cut=0.35), L("nu_hit17", -8)]], -19, 0.35),
    "bow_draw": ([[L("k_creak1", cut=0.45)], [L("k_creak2", cut=0.5)]], -26, 0.5),
    "bow_full": ([[L("k_metalLatch", rate=0.9), L("k_creak3", -10)]], -22, 0.25),
    "bow_release": ([[L("r_swing3", rate=1.2), L("k_beltHandle1", -6)], [L("r_swing2", rate=1.25), L("k_beltHandle2", -6)]],
                    -18, 0.3),
    "arrow_hit_wall": (variants("b_wood_hit_03", "a_wooden_02", "b_wood_04", "a_wooden_03"), -21, 0.3),
    "arrow_stick": ([[L("k_chop"), L("nu_hit16", -8)], [L("k_chop", rate=0.9), L("nu_hit14", -8)]], -17, 0.3),
    "enemy_death": ([[L("nu_hit35", cut=0.5), L("r_ogre5", -8, at=0.03)], [L("nu_hit36", cut=0.5), L("r_ogre1", -8, at=0.03)],
                     [L("nu_hit24", cut=0.5), L("r_ogre2", -9, at=0.03)]], -14, 0.7),
    "player_hurt": (variants("nu_hit06", "nu_hit10", "nu_hit12", cut=0.3), -15, 0.3),
    "player_death": ([[L("nu_hit21", cut=0.45), L("a_slam_03", -4, at=0.32), L("k_cloth1", -10, at=0.25)]], -13, 1.0),
    "explosion": ([[L("a_explosion"), L("b_thunder_01", 4, lp=500, cut=1.3), L("nu_hit22", -4, lp=1500)],
                   [L("a_explosion", rate=0.85), L("b_thunder_01", 4, lp=420, cut=1.3, rate=0.9), L("nu_hit33", -4, lp=1500)]],
                  -11, 1.3),
    "bomb_throw": (variants("r_cloth", "k_cloth1", rate=0.85), -22, 0.35),
    "spike": (variants("r_sword-unsheathe", "r_sword-unsheathe3", "r_sword-unsheathe5", lp=7000), -22, 0.35),
    "pendulum_whoosh": ([[L("b_air_02", rate=0.75, lp=3500)], [L("b_air_02", rate=0.68, lp=3000)]], -22, 0.8),
    "crate_break": ([[L("b_wood_01"), L("a_wooden_01", -3)], [L("b_wood_02"), L("b_wood_hit_01", -3)],
                     [L("b_wood_03"), L("b_wood_hit_02", -3)]], -16, 0.6),
    "pot_break": (variants("a_dishes_01", "a_dishes_02", "a_dishes_03", "a_dishes_04"), -17, 0.6),
    "pickup_health": ([[L("r_bubble"), L("r_bottle", -6, at=0.05)], [L("r_bubble2"), L("r_bottle", -6, at=0.05)]], -19, 0.5),
    "checkpoint": ([[L("a_bell_01", cut=1.2), L("a_gong_02", -10, cut=1.2)]], -19, 1.2),
    "gate_open": ([[L("b_door_03"), L("b_stones_02", -4, at=0.1), L("k_doorOpen_2", -6, at=0.05)]], -17, 1.0),
    "boss_roar": ([[L("r_giant2", rate=0.8, lp=5000)], [L("r_giant5", rate=0.78, lp=5000)]], -12, 1.2),
    "ui_click": ([[L("r_interface1")]], -20, 0.2),
    "pickup_coin": ([[L("a_bell_01", rate=2.2, cut=0.35), L("a_metal_01", -12, rate=1.8, cut=0.2)],
                     [L("a_bell_01", rate=2.5, cut=0.35), L("a_metal_01", -12, rate=2.0, cut=0.2)]], -21, 0.35),
    "pickup_power": ([[L("a_gong_02", -4, rate=1.6, cut=0.8), L("a_bell_01", -3, rate=1.3, cut=0.8), L("b_air_03", -8, rate=1.4)]], -17, 0.8),
    "slam_impact": ([[L("a_slam_03"), L("b_thunder_01", 0, lp=350, cut=0.9), L("nu_hit22", -3, lp=2500)],
                     [L("a_slam_02"), L("b_thunder_01", 0, lp=300, cut=0.9, rate=0.9), L("nu_hit34", -3, lp=2500)]], -11, 0.9),
    "special_whoosh": ([[L("k_knifeSlice2"), L("b_air_03", -4, rate=0.75)], [L("k_knifeSlice"), L("b_air_03", -4, rate=0.7)]],
                       -17, 0.45),
}

# SfxId (số) -> (tên ở SFX, volume, pitchJitter, minInterval). Khớp enum SfxId.cs. fire_loop: file do sfx_gen.py sinh.
LIBRARY = [
    (1, "jump", 0.55, 0.06, 0.05), (2, "land", 0.6, 0.06, 0.08), (3, "dash", 0.7, 0.05, 0.08),
    (4, "slide", 0.55, 0.05, 0.1), (5, "footstep", 0.35, 0.08, 0.12),
    (6, "sword_swing", 0.75, 0.05, 0.05), (7, "punch_swing", 0.6, 0.06, 0.05), (8, "kick", 0.65, 0.05, 0.05),
    (9, "hit_flesh", 0.85, 0.06, 0.04), (10, "hit_crit", 0.95, 0.04, 0.06), (11, "hit_block", 0.75, 0.05, 0.06),
    (12, "bow_draw", 0.45, 0.03, 0.15), (13, "bow_full", 0.5, 0.0, 0.2), (14, "bow_release", 0.75, 0.05, 0.05),
    (15, "arrow_hit_wall", 0.6, 0.08, 0.05), (16, "arrow_stick", 0.75, 0.05, 0.05),
    (17, "enemy_death", 0.8, 0.06, 0.08), (18, "player_hurt", 0.85, 0.04, 0.12), (19, "player_death", 0.95, 0.0, 0.5),
    (20, "explosion", 0.95, 0.05, 0.08), (21, "bomb_throw", 0.6, 0.06, 0.1), (22, "fire_loop", 0.45, 0.05, 0.3),
    (23, "spike", 0.5, 0.06, 0.15), (24, "pendulum_whoosh", 0.5, 0.05, 0.25),
    (25, "crate_break", 0.8, 0.06, 0.06), (26, "pot_break", 0.75, 0.06, 0.06),
    (27, "pickup_health", 0.7, 0.03, 0.1), (28, "checkpoint", 0.7, 0.0, 0.5), (29, "gate_open", 0.8, 0.0, 0.5),
    (30, "boss_roar", 0.95, 0.03, 1.0), (31, "ui_click", 0.6, 0.03, 0.03),
    (32, "slam_impact", 0.95, 0.04, 0.1), (33, "special_whoosh", 0.75, 0.05, 0.06),
    (34, "pickup_coin", 0.55, 0.06, 0.04), (35, "pickup_power", 0.8, 0.0, 0.3),
]


# ------------------------------------------------------------------ xử lý

def read_src(name):
    with wave.open(os.path.join(SRC_DIR, name + ".wav"), "rb") as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2 and w.getframerate() == SR, name
        return np.frombuffer(w.readframes(w.getnframes()), dtype="<i2").astype(float) / 32768


def onepole(x, cutoff):
    """Lọc trầm 1 cực, chạy 2 lần (thuận + ngược) => dốc hơn, không lệch pha."""
    a = 1 - math.exp(-2 * math.pi * cutoff / SR)
    for _ in range(2):
        y = np.empty_like(x)
        acc = 0.0
        for i in range(len(x)):
            acc += a * (x[i] - acc)
            y[i] = acc
        x = y[::-1]
    return x


def trim_start(x, rel_db=-36, pre=0.004):
    pk = np.max(np.abs(x))
    if pk <= 0:
        return x
    idx = np.nonzero(np.abs(x) > pk * 10 ** (rel_db / 20))[0]
    return x[max(0, idx[0] - int(pre * SR)):]


def trim_end(x, rel_db=-48):
    pk = np.max(np.abs(x))
    if pk <= 0:
        return x
    idx = np.nonzero(np.abs(x) > pk * 10 ** (rel_db / 20))[0]
    return x[:idx[-1] + 1]


def layer(spec):
    x = trim_start(read_src(spec["src"]))
    if spec["cut"]:
        x = x[:int(spec["cut"] * SR)]
    if spec["rate"] != 1.0:
        n = int(len(x) / spec["rate"])
        x = np.interp(np.arange(n) * spec["rate"], np.arange(len(x)), x)
    if spec["lp"]:
        x = onepole(x, spec["lp"])
    if spec["hp"]:
        x = x - onepole(x, spec["hp"])
    return x * 10 ** (spec["db"] / 20)


def render(layers, target_rms, max_len):
    parts = []
    for spec in layers:
        x = layer(spec)
        o = int(spec["at"] * SR)
        parts.append(np.concatenate([np.zeros(o), x]))
    n = max(len(p) for p in parts)
    y = sum(np.pad(p, (0, n - len(p))) for p in parts)
    y = trim_end(y)[:int(max_len * SR)]
    y = y - np.mean(y)
    fin, fout = min(len(y), int(0.002 * SR)), min(len(y), int(min(0.06, len(y) / SR * 0.3) * SR))
    y[:fin] *= np.linspace(0, 1, fin)
    y[len(y) - fout:] *= np.linspace(1, 0, fout) ** 2
    # RMS đo trên phần có tiếng (> -30 dB so với đỉnh) để âm dài có đuôi không bị đẩy quá to
    a = np.abs(y)
    active = y[a > a.max() * 10 ** (-30 / 20)]
    rms = math.sqrt(float(np.mean(active ** 2)))
    gain = min(10 ** (target_rms / 20) / rms, 10 ** (-1.0 / 20) / a.max())
    return y * gain


def write_wav(path, x):
    pcm = np.clip(np.round(x * 32767), -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def file_names(name, count):
    return [name if i == 0 else "%s_%d" % (name, i + 1) for i in range(count)]


def stats(x):
    a = np.abs(x)
    active = x[a > a.max() * 10 ** (-30 / 20)]
    return len(x) / SR, 20 * math.log10(a.max()), 10 * math.log10(float(np.mean(active ** 2))), float(np.mean(x))


def main():
    G.ensure_folder(G.SFX_DIR)
    guids, report, bad = {}, [], 0
    for name, (vars_, target, max_len) in SFX.items():
        files = file_names(name, len(vars_))
        for fname, layers in zip(files, vars_):
            path = os.path.join(G.SFX_DIR, fname + ".wav")
            x = render(layers, target, max_len)
            write_wav(path, x)
            G.ensure_meta(path, G.AUDIO_META, load=0, quality=1, preload=1, background=0)
            dur, pk, rms, dc = stats(x)
            ok = pk < -0.9 and abs(dc) < 0.005 and 0.03 < dur <= max_len + 1e-6 and abs(np.max(np.abs(x[-50:]))) < 0.05
            bad += not ok
            report.append("%-20s %5.2fs  peak %6.2f  rms %6.2f (muc tieu %d)  %s" % (fname, dur, pk, rms, target, "OK" if ok else "FAIL"))
        guids[name] = [G.existing_guid(os.path.join(G.SFX_DIR, f + ".wav.meta")) for f in files]
    fire = G.existing_guid(os.path.join(G.SFX_DIR, "fire_loop.wav.meta"))
    music = {f: G.existing_guid(os.path.join(G.MUSIC_DIR, f + ".wav.meta")) for _, f, _ in G.MUSIC_LIBRARY}
    if fire is None or None in music.values():
        raise SystemExit("Thiếu fire_loop / nhạc — chạy sfx_gen.py trước")
    guids["fire_loop"] = [fire]
    write_library(guids, music)
    # file .wav cũ (bộ tổng hợp) không còn trong thư viện => báo để xoá
    used = {f for n, (v, _, _) in SFX.items() for f in file_names(n, len(v))} | {"fire_loop"}
    stale = sorted(f[:-4] for f in os.listdir(G.SFX_DIR) if f.endswith(".wav") and f[:-4] not in used)
    print("\n".join(report))
    print("%d clip, %d FAIL" % (len(report), bad))
    if stale:
        print("File không còn dùng (xoá kèm .meta): " + ", ".join(stale))
    return 1 if bad else 0


def write_library(guids, music):
    script_guid = G.existing_guid(G.LIB_SCRIPT_META)
    lines = [
        "%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
        "  m_ObjectHideFlags: 0", "  m_CorrespondingSourceObject: {fileID: 0}", "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}", "  m_GameObject: {fileID: 0}", "  m_Enabled: 1", "  m_EditorHideFlags: 0",
        "  m_Script: {fileID: 11500000, guid: %s, type: 3}" % script_guid,
        "  m_Name: AudioLibrary", "  m_EditorClassIdentifier: ", "  sfx:",
    ]
    for sid, name, vol, jit, gap in LIBRARY:
        lines += ["  - id: %d" % sid, "    clips:"]
        lines += ["    - {fileID: 8300000, guid: %s, type: 3}" % g for g in guids[name]]
        lines += ["    volume: %g" % vol, "    pitchJitter: %g" % jit, "    minInterval: %g" % gap]
    lines.append("  music:")
    for mid, f, vol in G.MUSIC_LIBRARY:
        lines += ["  - id: %d" % mid, "    clip: {fileID: 8300000, guid: %s, type: 3}" % music[f], "    volume: %g" % vol]
    lines.append("  musicCrossfade: 0.8")
    G.write_text(G.LIB_ASSET, "\n".join(lines) + "\n")
    G.ensure_meta(G.LIB_ASSET, G.ASSET_META)


if __name__ == "__main__":
    sys.exit(main())
