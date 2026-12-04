"""Sinh Assets/Resources/Levels/Level1.json + Level2.json và ảnh preview Docs/levels/Level*_preview.png.

Chạy:  python -I -B Docs/levels/build_levels.py            (từ thư mục gốc project)
Toạ độ world của Unity. G = mặt sàn chuẩn (-2.27, trùng sàn đấu trường boss trong SampleScene).
Trong file này độ cao viết tương đối so với G (h=2 nghĩa là y = G + 2).
Luật thiết kế kiểm ở đây (bản Python của LevelLayout.Validate) + EditMode test LevelLayoutTests.
Đấu trường boss (arenaMinX..arenaMaxX) do LevelBuilder dựng bằng code: dời boss + trigger vào giữa, 2 cột đá (ArenaPillars)
trồi lên ở [arenaMinX-1, arenaMinX] và [arenaMaxX, arenaMaxX+1] khi vào trận. Layout chỉ cần sàn phẳng ở G, rộng ≥ 18.
Bục "platform" = bệ một chiều (PlatformEffector2D): nhảy xuyên từ dưới lên; "block" = khối đặc (trần, xà, gờ, tường trên cổng).
"""
import json
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_JSON = os.path.join(ROOT, 'Assets', 'Resources', 'Levels')
OUT_DOC = os.path.join(ROOT, 'Docs', 'levels')

G = -2.27
DEEP = -36.0          # đáy mảnh ground (che hết vùng dưới)
MAX_STEP = 2.0
MAX_JUMP_GAP = 3.0
CRUMBLE_HALF = 1.0

# ---- tầm nhảy của player (khớp LevelLayout.JumpReach) ----
# Data/PlayerStats.asset: jumpForce 13 (vận tốc lên tức thì, JumpState.SetVelocityY), moveSpeed 5 (điều khiển ngang trên không);
# trọng lực = Physics2D 9.81 × Rigidbody2D.gravityScale 4 của Player (Level1/2.unity) = 39.24. Không tính dash (dư an toàn).
JUMP_SPEED = 13.0
RUN_SPEED = 5.0
GRAVITY = 9.81 * 4.0
JUMP_APEX = JUMP_SPEED ** 2 / (2 * GRAVITY)      # 2.153 => bậc / bệ cao tối đa MAX_STEP 2.0
REACH_MARGIN = 0.9                               # chỉ tin 90% tầm xa lý thuyết (chạy đà chưa đủ, nhả nút sớm)
ARENA_MIN_WIDTH = 18.0                           # đấu trường boss tối thiểu (thiết kế ~20)
ARENA_PILLAR = 1.0                               # bề rộng cột đá hai đầu đấu trường
ENEMY_KEYS = {'MeleeEnemy', 'Axeman', 'Knight', 'Stalker', 'Imp', 'Spider', 'Shieldbearer', 'Bomber', 'Exploder'}
EDGE_CLEAR = 2.0      # quái cách mép rơi (hố / mép bục) tối thiểu
HAZARD_CLEAR = 2.0    # quái cách vùng nguy hiểm của bẫy tối thiểu
PENDULUM_REACH = math.sin(math.radians(60))  # rìu con lắc: × độ dài xích (biên độ 60°) + bladeRadius 0.55
SHOULDER = 1.2        # điểm bắn cung so với chân
BOW_RANGE = 10.0      # tầm bắn tin được để mở bia
TARGET_RADIUS = 0.3   # collider bia (BowTarget.prefab)
NO_REACH_KEYS = {'BowTarget', 'Gate', 'Pendulum', 'ArrowTurret', 'SpikeTrap', 'CrumblePlatform'}  # đồ không cần player đứng tới
INTRO_RADIUS = 4.5    # Level1: lần đầu gặp mỗi mối nguy => không có mối nguy loại khác trong bán kính này
INTRO_KEYS = ENEMY_KEYS | {'SpikeTrap', 'Pendulum', 'ArrowTurret', 'ExplosiveBarrel'}


def jump_reach(rise):
    """Quãng ngang tối đa khi chạy nhảy tới mặt cao hơn `rise` (âm = thấp hơn); -1 nếu không với tới."""
    disc = JUMP_SPEED ** 2 - 2 * GRAVITY * rise
    if disc < 0:
        return -1.0
    return RUN_SPEED * (JUMP_SPEED + math.sqrt(disc)) / GRAVITY


def pendulum_reach(p):
    return (p['length'] or 2.5) * PENDULUM_REACH + 0.55


def r(v):
    return round(v + 0.0, 3)


class Level:
    def __init__(self, lid, title, subtitle, next_scene, final, boss, arena, min_x, max_x, max_h, theme=''):
        self.d = dict(id=lid, title=title, subtitle=subtitle, nextScene=next_scene, finalLevel=final, boss=boss,
                      arenaMinX=arena[0], arenaMaxX=arena[1], startX=0, startY=G, exitX=0, exitY=G,
                      deathY=r(G - 3.73), minX=min_x, maxX=max_x, minY=r(G - 3.93), maxY=r(G + max_h),
                      theme=theme, terrain=[], placements=[])
        self.beats = []  # (x, chữ) cho preview + doc
        self.teach = False  # màn dạy: kiểm luật "giới thiệu riêng lẻ" (INTRO_RADIUS)

    # ---- terrain ----
    def ground(self, x0, x1, h=0.0, assist=''):
        self.d['terrain'].append(dict(type='ground', x0=x0, x1=x1, top=r(G + h), bottom=DEEP, assist=assist))

    def block(self, x0, x1, top_h, bottom_h, kind='block'):
        self.d['terrain'].append(dict(type=kind, x0=x0, x1=x1, top=r(G + top_h), bottom=r(G + bottom_h), assist=''))

    def platform(self, x0, x1, top_h, thick=0.25):
        """Bệ một chiều mỏng (nhảy xuyên từ dưới lên)."""
        self.block(x0, x1, top_h, top_h - thick, kind='platform')

    def ladder(self, x, bottom_h, top_h, width=1.0):
        self.d['terrain'].append(dict(type='ladder', x0=r(x - width / 2), x1=r(x + width / 2),
                                      top=r(G + top_h), bottom=r(G + bottom_h), assist=''))

    # ---- placement ----
    def put(self, key, x, on=0.0, h=0.0, phase=0.0, length=0.0, elite=-1.0, force_elite=False, facing=0,
            drop=-1.0, pid='', links=None):
        self.d['placements'].append(dict(key=key, x=x, y=r(G + on), h=h, phase=phase, length=length,
                                         eliteChance=elite, forceElite=force_elite, facing=facing,
                                         dropChance=drop, id=pid, links=links or []))

    def start(self, x, on=0.0):
        self.d['startX'], self.d['startY'] = x, r(G + on)

    def exit(self, x, on=0.0):
        self.d['exitX'], self.d['exitY'] = x, r(G + on)

    def beat(self, x, text):
        self.beats.append((x, text))


# ======================================================================
# LEVEL 1 — "Ruined Outpost" (~125u): mỗi thứ gặp 1 lần riêng lẻ ở chỗ an toàn -> 1 đoạn ghép -> đấu trường Demon 20u
# ======================================================================
def level1():
    L = Level('Level1', 'LEVEL 1', 'Ruined Outpost', 'Level2', False, 'Demon', (39.0, 59.0),
              min_x=-60.0, max_x=65.0, max_h=10.0)
    L.teach = True
    L.start(-58)
    # --- nền chính ---
    L.ground(-60, -41)
    L.ground(-41, -33, 1.0)            # bậc 1 (nhảy lên) — rìu con lắc + CP1
    #                                    hố 1: -33..-30.5 (2.5)
    L.ground(-30.5, -25.5)
    #                                    hố 2: -25.5..-19.5 (6) + 2 bục sụp
    L.ground(-19.5, -8)
    L.ground(-8, -3, 2.0)              # gờ của Lính ném bom (bậc 2)
    L.ground(-3, 65)                   # tháp tên, cổng sắt, đoạn ghép, đấu trường Demon (39..59), cổng ra

    # A. Khởi động: hũ + thùng (đập vỡ, rơi bình máu)
    L.beat(-55, 'A hũ/thùng')
    L.put('Pot', -55.5)
    L.put('Crate', -54.3)
    # B. Bệ một chiều đầu tiên: nhảy xuyên lên lấy hũ
    L.beat(-50.5, 'B bệ 1 chiều')
    L.platform(-52, -49, 1.8)
    L.put('Pot', -50.5, on=1.8)
    # C. Gai đơn
    L.beat(-46, 'C gai')
    L.put('SpikeTrap', -46)
    # D. Lính thường đầu tiên (đất trống, sát chân bậc)
    L.beat(-41.5, 'D lính')
    L.put('MeleeEnemy', -41.5, elite=0)
    # E. Rìu con lắc trên bậc, rồi đền CP1
    L.beat(-36.5, 'E rìu')
    L.put('Pendulum', -36.5, on=1.0, h=3.4)
    L.block(-37.7, -35.3, 1.0 + 3.8, 1.0 + 3.4)   # xà treo rìu
    L.put('CheckpointShrine', -33.8, on=1.0)
    L.beat(-33.8, 'CP1')
    # F. Hố 2.5 rồi thùng nổ (đập / bắn từ xa)
    L.beat(-28, 'F thùng nổ')
    L.put('ExplosiveBarrel', -28)
    # G. Hố rộng + 2 bục sụp
    L.beat(-22.5, 'G bục sụp')
    L.put('CrumblePlatform', -24.1, on=0.2)
    L.put('CrumblePlatform', -20.9, on=0.2)
    # H. Nhện dưới mái thấp
    L.beat(-14.5, 'H nhện')
    L.block(-17, -12, 5.0, 3.4)
    L.put('Spider', -14.5, h=3.0, elite=0)
    # I. Khiên thủ
    L.beat(-10, 'I khiên thủ')
    L.put('Shieldbearer', -10, elite=0)
    # J. Lính ném bom trên gờ
    L.beat(-5.5, 'J ném bom')
    L.put('Bomber', -5.5, on=2.0, elite=0)
    # K. Lính tự nổ
    L.beat(0.5, 'K tự nổ')
    L.put('Exploder', 0.5, elite=0)
    # L. Tháp tên (bắn sang trái, phá được) — đứng một mình, tầm 9 không với tới lính tự nổ
    L.beat(10, 'L tháp tên')
    L.put('ArrowTurret', 10, facing=-1)
    # M. Cổng sắt: bia treo trên vách cổng, bắn từ đường tới; tường trên cổng không nhảy qua được
    L.beat(14, 'M bia/cổng')
    L.put('BowTarget', 13.6, h=3.6, links=['gate1'])
    L.put('Gate', 14.5, pid='gate1')
    L.block(14, 15, 10.0, 3.0)
    L.put('CheckpointShrine', 16.5)
    L.beat(16.5, 'CP2')
    # --- GHÉP: gai + lính, bệ có lính ném bom, gai lệch nhịp, lính tự nổ ---
    L.beat(22.5, 'P1 gai+lính')
    L.put('SpikeTrap', 19.5)
    L.put('MeleeEnemy', 22.5, elite=0.1)
    L.beat(26.5, 'P2 bệ+bom')
    L.platform(24.5, 28.5, 1.8)
    L.put('Bomber', 26.5, on=1.8, elite=0.1)
    L.put('Pot', 25.2, on=1.8)
    L.put('SpikeTrap', 30.5, phase=1.0)
    L.beat(33.5, 'P3 tự nổ')
    L.put('Exploder', 33.5, elite=0.1)
    # Trước boss
    L.put('CheckpointShrine', 36.5)
    L.beat(36.5, 'CP3')
    L.beat(49, 'BOSS Demon (cột đá)')
    L.exit(62)
    L.beat(62, 'EXIT')
    return L


# ======================================================================
# LEVEL 2 — "Fortress Ascent" (~165u): ghép các thứ Level 1 đã dạy + quái nặng + leo cao (thang, bật tường, bệ một chiều)
# + 1 câu đố bia/cổng (bắn từ đỉnh tháp) -> đấu trường Unmaker 20u
# ======================================================================
def level2():
    L = Level('Level2', 'LEVEL 2', 'Fortress Ascent', 'Level1', True, 'Unmaker', (42.5, 62.5),
              min_x=-96.0, max_x=68.5, max_h=18.3, theme='L2')
    L.start(-94)
    # --- nền chính ---
    L.ground(-96, -76)
    L.ground(-76, -66, 6.0, assist='ladder')     # tháp: leo thang, đỉnh = chỗ bắn bia
    L.ground(-66, -46)
    L.ground(-46, -30, 7.0, assist='walljump')   # cao nguyên: bật tường giữa trụ treo và vách
    L.ground(-30, -7)
    #                                              hố -7..1 (8) + 3 bục sụp, tháp tên bắn ngang
    L.ground(1, 68.5)                            # tới hết đấu trường Unmaker (42.5..62.5, dựng bằng code) + cổng ra

    # A. Khởi động: hũ / thùng, Axeman trên đất trống, 3 gai sóng
    L.beat(-90, 'A hũ + Axeman')
    L.put('Pot', -91)
    L.put('Crate', -89.8)
    L.put('Axeman', -85, elite=0.15)
    L.beat(-80.5, 'B gai sóng')
    L.put('SpikeTrap', -81.5)
    L.put('SpikeTrap', -80.5, phase=0.5)
    L.put('SpikeTrap', -79.5, phase=1.0)
    # C. Tháp: leo thang trong lúc bị ném bom
    L.beat(-71, 'C tháp thang + bom')
    L.ladder(-76.6, 0, 7.0)
    L.put('Bomber', -71, on=6.0, elite=0.15)
    L.put('Pot', -67.6, on=6.0)
    # D. Câu đố bia/cổng: bia nằm trên mái che (dưới đất bị mái chặn) -> bắn từ đỉnh tháp;
    #    dưới mái 3 gai lệch nhịp, lính tự nổ chờ chỗ đáp (bắn từ tháp), tháp tên gác cổng
    L.beat(-61, 'D bia trên mái / cổng')
    L.put('Exploder', -64.5, elite=0.15)
    L.block(-62, -58, 5.0, 4.4)                  # mái che bia
    L.put('BowTarget', -60, on=5.0, h=0.8, links=['gate1'])
    L.block(-60.3, -59.7, 5.8, 5.0)              # bệ đỡ bia trên mái
    for x, ph in ((-61.5, 0.0), (-60.5, 0.6), (-59.5, 1.2)):
        L.put('SpikeTrap', x, phase=ph)
    L.put('ArrowTurret', -57.6, facing=-1)
    L.put('Gate', -55.5, pid='gate1')
    L.block(-56, -55, 18.3, 3.0)                 # tường trên cổng (không nhảy qua được)
    L.put('CheckpointShrine', -53)
    L.beat(-53, 'CP1')
    # E. Bật tường lên cao nguyên; trên đó Khiên thủ có thùng nổ sau lưng, Lính ném bom, 2 gai lệch nhịp
    L.beat(-48, 'E bật tường')
    L.block(-51, -49, 7.0, 2.2)                  # trụ treo (đi dưới được), cách vách 3
    L.put('Pot', -44.5, on=7.0)
    L.beat(-39, 'F khiên + TNT + bom')
    L.put('Shieldbearer', -42, on=7.0, elite=0.2)
    L.put('ExplosiveBarrel', -40.8, on=7.0)
    L.put('Bomber', -36.5, on=7.0, elite=0.2)
    L.put('SpikeTrap', -33, on=7.0)
    L.put('SpikeTrap', -32, on=7.0, phase=1.4)
    # G. Nhảy xuống, rìu (cách chỗ đáp), đền, hầm nhện có lính tự nổ; thang lên mái hầm (thưởng)
    L.beat(-22.5, 'G rìu')
    L.put('Pendulum', -22.5, h=3.4)
    L.block(-23.7, -21.3, 3.8, 3.4)              # xà treo rìu
    L.put('CheckpointShrine', -18.5)
    L.beat(-18.5, 'CP2')
    L.ladder(-17.5, 0, 5.8)                      # thang lên mái hầm
    L.block(-17, -7, 5.0, 3.3)                   # mái hầm (trần thấp: không nhảy né nhện)
    L.put('HealthPickup', -13, on=5.0, h=0.5)
    L.put('Pot', -10, on=5.0)
    L.beat(-12, 'H hầm nhện + tự nổ')
    L.put('Spider', -13.5, h=3.0, elite=0.2)
    L.put('Exploder', -9.5, elite=0.2)
    # I. Hố 8 + 3 bục sụp, tháp tên bắn ngang qua bục
    L.beat(-3, 'I bục sụp + tháp tên')
    for x in (-5.6, -3.0, -0.4):
        L.put('CrumblePlatform', x, on=0.4)
    L.put('ArrowTurret', 3.5, facing=-1)
    # J. Knight ép tinh anh (mini-boss), 2 tầng bệ một chiều có Lính ném bom, Stalker cạnh thùng nổ, Axeman
    L.beat(10, 'J Knight tinh anh')
    L.put('Knight', 10, force_elite=True)
    L.beat(17, 'K bệ 2 tầng + bom')
    L.platform(13, 16, 1.8)
    L.put('Pot', 14.5, on=1.8)
    L.platform(16.5, 21.5, 3.6)
    L.put('Bomber', 19, on=3.6, elite=0.3)
    L.beat(25, 'L Stalker + TNT, Axeman')
    L.put('ExplosiveBarrel', 23.5)
    L.put('Stalker', 25, elite=0.25)
    L.put('Axeman', 28.5, elite=0.25)
    L.put('CheckpointShrine', 32.5)
    L.beat(32.5, 'CP3')
    L.put('Pot', 35.5)
    L.put('Crate', 36.7)
    L.beat(52.5, 'BOSS Unmaker (cột đá)')
    L.exit(65.5)
    L.beat(65.5, 'EXIT')
    return L


# ======================================================================
# Kiểm luật (khớp LevelLayout.Validate)
# ======================================================================
def support_at(d, x, y, tol=0.05):
    for t in d['terrain']:
        if t['type'] in ('ground', 'block', 'platform') and t['x0'] - 0.01 <= x <= t['x1'] + 0.01 and abs(t['top'] - y) <= tol:
            return t
    return None


def floor(d):
    return sorted([t for t in d['terrain'] if t['type'] == 'ground'], key=lambda t: t['x0'])


def pits(d):
    out, cur = [], d['minX']
    for g in floor(d):
        if g['x0'] > cur + 0.01:
            out.append((cur, g['x0']))
        cur = max(cur, g['x1'])
    if d['maxX'] > cur + 0.01:
        out.append((cur, d['maxX']))
    return out


def largest_hole(d, a, b):
    spans = [(p['x'] - CRUMBLE_HALF, p['x'] + CRUMBLE_HALF) for p in d['placements'] if p['key'] == 'CrumblePlatform']
    spans += [(t['x0'], t['x1']) for t in d['terrain'] if t['type'] in ('block', 'platform') and t['top'] < G + 4]
    spans.sort()
    cur, big = a, 0.0
    for s0, s1 in spans:
        if s1 <= a or s0 >= b:
            continue
        big = max(big, s0 - cur)
        cur = max(cur, s1)
    return max(big, b - cur)


def has_assist(d, lo, hi):
    edge = hi['x0']
    if hi['assist'] == 'ladder':
        return any(t['type'] == 'ladder' and min(abs(t['x1'] - edge), abs(t['x0'] - edge)) <= 1.0
                   and t['bottom'] <= lo['top'] + 0.5 and t['top'] >= hi['top'] + 0.5 for t in d['terrain'])
    if hi['assist'] == 'walljump':
        return any(t['type'] in ('block', 'wall') and t['top'] >= hi['top'] - 1 and 1.5 <= edge - t['x1'] <= 4
                   and t['bottom'] <= lo['top'] + MAX_STEP + 0.5 for t in d['terrain'])
    if hi['assist'] == 'stairs':
        return any(t['type'] in ('block', 'platform') and t['x1'] >= edge - 4 and t['x0'] <= edge
                   and t['top'] - lo['top'] <= MAX_STEP and hi['top'] - t['top'] <= MAX_STEP for t in d['terrain'])
    return False


def validate(d, keys):
    e = []
    if not support_at(d, d['startX'], d['startY']):
        e.append('start không trên nền')
    if not support_at(d, d['exitX'], d['exitY']):
        e.append('exit không trên nền')
    x = d['arenaMinX']
    while x <= d['arenaMaxX']:
        if not support_at(d, x, G):
            e.append('sàn đấu trường hở %.1f' % x)
            break
        x += 0.5
    if d['exitX'] <= d['arenaMaxX'] + ARENA_PILLAR + 0.5:
        e.append('exit trước / trong cột đấu trường')
    if d['arenaMaxX'] - d['arenaMinX'] < ARENA_MIN_WIDTH:
        e.append('đấu trường hẹp %.1f < %.0f' % (d['arenaMaxX'] - d['arenaMinX'], ARENA_MIN_WIDTH))
    fl = floor(d)
    for a, b in zip(fl, fl[1:]):
        if b['x0'] < a['x1'] - 0.01:
            e.append('ground chồng %s' % b['x0'])
    for p in d['placements']:
        if p['key'] not in keys:
            e.append('key lạ ' + p['key'])
        if not (d['minX'] <= p['x'] <= d['maxX'] and d['minY'] <= p['y'] + p['h'] <= d['maxY']):
            e.append('%s x=%s ngoài biên' % (p['key'], p['x']))
        if p['key'] != 'CrumblePlatform' and not support_at(d, p['x'], p['y']):
            e.append('%s x=%s y=%s không có nền' % (p['key'], p['x'], p['y']))
        if d['arenaMinX'] - ARENA_PILLAR - 0.5 < p['x'] < d['arenaMaxX'] + ARENA_PILLAR + 0.5:
            e.append('%s trong đấu trường / chỗ cột' % p['key'])
    cps = sorted(p['x'] for p in d['placements'] if p['key'] == 'CheckpointShrine')
    if not 2 <= len(cps) <= 3:
        e.append('số checkpoint %d' % len(cps))
    if cps and d['arenaMinX'] - cps[-1] > 12:
        e.append('checkpoint cuối xa đấu trường')
    if any(not (d['startX'] < c < d['arenaMinX']) for c in cps):
        e.append('checkpoint ngoài khoảng start..arena')
    ids = {p['id']: p for p in d['placements'] if p['id']}
    for t in [p for p in d['placements'] if p['key'] == 'BowTarget']:
        if not t['links']:
            e.append('bia không nối cổng')
        for l in t['links']:
            g = ids.get(l)
            if not g or g['key'] != 'Gate':
                e.append('link %s không phải Gate' % l)
            elif t['x'] >= g['x']:
                e.append('bia sau cổng')
    for g in [p for p in d['placements'] if p['key'] == 'Gate']:
        top = g['y'] + 3
        if not any(t['type'] not in ('ladder',) and t['x0'] <= g['x'] <= t['x1'] and top - 0.5 <= t['bottom'] <= top + 0.05
                   and t['top'] >= top + 4 for t in d['terrain']):
            e.append('cổng %s không có tường trên' % g['id'])
        if not any(g['id'] in t['links'] for t in d['placements'] if t['key'] == 'BowTarget'):
            e.append('cổng %s không có bia' % g['id'])
    for a, b in pits(d):
        if a <= d['minX'] + 0.01 or b >= d['maxX'] - 0.01:
            e.append('hố chạm mép')
            continue
        h = largest_hole(d, a, b)
        if h > MAX_JUMP_GAP + 0.01:
            e.append('hố %.1f..%.1f trống %.1f' % (a, b, h))
    for lo, hi in zip(fl, fl[1:]):
        if abs(hi['x0'] - lo['x1']) > 0.01:
            continue
        if hi['top'] - lo['top'] > MAX_STEP and not has_assist(d, lo, hi):
            e.append('bậc x=%s cao %.1f thiếu assist' % (hi['x0'], hi['top'] - lo['top']))
    e += check_reach(d)
    e += check_enemies(d)
    e += check_targets(d)
    return e


# ---- tầm với: đồ thị mặt đứng (khớp LevelLayout.ReachableSupports) ----
def supports(d):
    out = [t for t in d['terrain'] if t['type'] in ('ground', 'block', 'platform')]
    out += [dict(type='crumble', x0=p['x'] - CRUMBLE_HALF, x1=p['x'] + CRUMBLE_HALF, top=p['y'], bottom=p['y'] - 0.34, assist='')
            for p in d['placements'] if p['key'] == 'CrumblePlatform']
    return out


def can_move(a, b):
    """Từ mặt a tới được mặt b bằng đi / nhảy thường (không dash, không thang)."""
    rise = b['top'] - a['top']
    if rise > MAX_STEP + 1e-3:
        return False
    gap = max(b['x0'] - a['x1'], a['x0'] - b['x1'])
    if gap > 1e-3:
        return gap <= jump_reach(rise) * REACH_MARGIN
    if rise > 1e-3:
        if b['type'] == 'platform':  # bệ một chiều: nhảy thẳng xuyên lên từ ngay bên dưới
            return min(a['x1'], b['x1']) - max(a['x0'], b['x0']) >= 0.3
        return a['x0'] < b['x0'] - 0.3 or a['x1'] > b['x1'] + 0.3  # khối đặc: lên từ cạnh bên
    return b['x0'] < a['x0'] - 0.3 or b['x1'] > a['x1'] + 0.3     # bước khỏi mép a rơi xuống b


def reachable(d):
    sp = supports(d)
    n = len(sp)
    adj = [set() for _ in range(n)]
    for i in range(n):
        for j in range(n):
            if i != j and can_move(sp[i], sp[j]):
                adj[i].add(j)
    for lad in [t for t in d['terrain'] if t['type'] == 'ladder']:
        cx = (lad['x0'] + lad['x1']) / 2
        touch = [i for i, t in enumerate(sp) if lad['bottom'] - 0.5 <= t['top'] <= lad['top'] + 0.5
                 and t['x0'] - 1.0 <= cx <= t['x1'] + 1.0]
        for i in touch:
            adj[i].update(j for j in touch if j != i)
    fl = floor(d)
    for lo, hi in zip(fl, fl[1:]):
        if abs(hi['x0'] - lo['x1']) <= 0.01 and hi['assist'] and has_assist(d, lo, hi):
            adj[next(i for i, t in enumerate(sp) if t is lo)].add(next(i for i, t in enumerate(sp) if t is hi))
    start = [i for i, t in enumerate(sp) if t['x0'] - 0.01 <= d['startX'] <= t['x1'] + 0.01 and abs(t['top'] - d['startY']) <= 0.05]
    seen, todo = set(start), list(start)
    while todo:
        i = todo.pop()
        for j in adj[i]:
            if j not in seen:
                seen.add(j)
                todo.append(j)
    return [sp[i] for i in seen]


def check_reach(d):
    e = []
    reach = reachable(d)
    ids = {id(t) for t in reach}
    for t in d['terrain']:
        if t['type'] == 'platform' and id(t) not in ids:
            e.append('bệ %.1f..%.1f cao %.1f không với tới' % (t['x0'], t['x1'], t['top'] - G))
    for p in d['placements']:
        if p['key'] in NO_REACH_KEYS:
            continue
        s = support_at(d, p['x'], p['y'])
        if s is not None and id(s) not in ids:
            e.append('%s x=%s đứng trên mặt không với tới' % (p['key'], p['x']))
    return e


# ---- quái đứng chỗ trống (khớp LevelLayout enemy spacing) ----
def is_drop_edge(d, s, edge, side):
    probe = edge + side * 0.1
    return not any(t is not s and t['x0'] - 0.01 <= probe <= t['x1'] + 0.01 and t['top'] >= s['top'] - 0.6
                   for t in d['terrain'] if t['type'] in ('ground', 'block', 'platform'))


def hazard_radius(p):
    if p['key'] == 'SpikeTrap':
        return 0.5
    if p['key'] == 'Pendulum':
        return pendulum_reach(p)
    return None


def check_enemies(d):
    e = []
    hazards = [p for p in d['placements'] if hazard_radius(p) is not None]
    for p in d['placements']:
        if p['key'] not in ENEMY_KEYS:
            continue
        s = support_at(d, p['x'], p['y'])
        if s is None:
            continue
        for edge, side in ((s['x0'], -1), (s['x1'], 1)):
            if abs(p['x'] - edge) < EDGE_CLEAR - 1e-3 and is_drop_edge(d, s, edge, side):
                e.append('%s x=%s sát mép rơi x=%s' % (p['key'], p['x'], edge))
        for hz in hazards:
            if abs(hz['y'] - p['y']) <= 1.5 and abs(p['x'] - hz['x']) - hazard_radius(hz) < HAZARD_CLEAR - 1e-3:
                e.append('%s x=%s sát %s x=%s' % (p['key'], p['x'], hz['key'], hz['x']))
    return e


# ---- bia mở cổng bắn được từ đường tới (khớp LevelLayout.TargetHittable) ----
def seg_hits_box(a, b, box, eps=0.01):
    x0, y0, x1, y1 = box[0] + eps, box[1] + eps, box[2] - eps, box[3] - eps
    if x0 >= x1 or y0 >= y1:
        return False
    t0, t1 = 0.0, 1.0
    dx, dy = b[0] - a[0], b[1] - a[1]
    for pp, q in ((-dx, a[0] - x0), (dx, x1 - a[0]), (-dy, a[1] - y0), (dy, y1 - a[1])):
        if abs(pp) < 1e-9:
            if q < 0:
                return False
            continue
        t = q / pp
        if pp < 0:
            t0 = max(t0, t)
        else:
            t1 = min(t1, t)
        if t0 > t1:
            return False
    return True


def target_hittable(d, t, gate_x, reach):
    cx, cy = t['x'], t['y'] + t['h']
    k = TARGET_RADIUS * 0.9
    aims = ((cx, cy), (cx, cy + k), (cx - k, cy), (cx + k, cy), (cx, cy - k))
    boxes = [(o['x0'], o['bottom'], o['x1'], o['top']) for o in d['terrain'] if o['type'] != 'ladder']
    for s in reach:
        if s['type'] == 'crumble':
            continue
        x = s['x0'] + 0.3
        while x <= s['x1'] - 0.3 + 1e-6:
            if x < gate_x - 0.6:
                sx, sy = x, s['top'] + SHOULDER
                for ax, ay in aims:
                    dist = math.hypot(ax - sx, ay - sy)
                    if dist > BOW_RANGE or dist < 1.0 or math.degrees(math.atan2(ay - sy, abs(ax - sx))) < -45:
                        continue
                    if not any(seg_hits_box((sx, sy), (ax, ay), bx) for bx in boxes):
                        return True
            x += 0.5
    return False


def check_targets(d):
    e = []
    ids = {p['id']: p for p in d['placements'] if p['id']}
    reach = reachable(d)
    for t in [p for p in d['placements'] if p['key'] == 'BowTarget']:
        for l in t['links']:
            g = ids.get(l)
            if not g or g['key'] != 'Gate':
                continue
            if g['x'] - t['x'] > BOW_RANGE:
                e.append('bia x=%s xa cổng %s quá %.0f' % (t['x'], l, BOW_RANGE))
            if not target_hittable(d, t, g['x'], reach):
                e.append('bia x=%s không bắn được từ phía trước cổng %s' % (t['x'], l))
    return e


def check_intro(L):
    """Màn dạy: lần đầu gặp mỗi loại mối nguy thì quanh nó không có mối nguy loại khác."""
    e, seen = [], set()
    threats = sorted([p for p in L.d['placements'] if p['key'] in INTRO_KEYS], key=lambda p: p['x'])
    for p in threats:
        if p['key'] in seen:
            continue
        seen.add(p['key'])
        near = [o['key'] for o in threats if o['key'] != p['key'] and abs(o['x'] - p['x']) < INTRO_RADIUS - 1e-3]
        if near:
            e.append('giới thiệu %s x=%s lẫn với %s' % (p['key'], p['x'], ','.join(sorted(set(near)))))
    return e


# ======================================================================
# Preview PNG
# ======================================================================
COLORS = {
    'Crate': (176, 120, 60), 'Pot': (200, 150, 90), 'ExplosiveBarrel': (230, 50, 30), 'SpikeTrap': (240, 240, 240),
    'Pendulum': (255, 200, 0), 'CrumblePlatform': (150, 110, 80), 'ArrowTurret': (255, 120, 0),
    'BowTarget': (0, 220, 255), 'Gate': (120, 200, 255), 'CheckpointShrine': (80, 255, 120),
    'HealthPickup': (255, 80, 160), 'Spider': (190, 90, 255), 'Shieldbearer': (90, 140, 255),
    'Bomber': (255, 140, 60), 'Exploder': (255, 60, 60), 'MeleeEnemy': (255, 100, 100), 'Axeman': (255, 100, 100),
    'Knight': (255, 100, 100), 'Stalker': (255, 100, 100),
}
SHORT = {'Crate': 'Cr', 'Pot': 'Po', 'ExplosiveBarrel': 'TNT', 'SpikeTrap': '^', 'Pendulum': 'Axe', 'CrumblePlatform': '',
         'ArrowTurret': 'Tur', 'BowTarget': 'Tgt', 'Gate': 'Gate', 'CheckpointShrine': 'CP', 'HealthPickup': '+',
         'Spider': 'Spi', 'Shieldbearer': 'Shd', 'Bomber': 'Bmb', 'Exploder': 'Exp', 'MeleeEnemy': 'Mel',
         'Axeman': 'Axm', 'Knight': 'Kn*', 'Stalker': 'Stk'}


def render(L, path, rows=2):
    from PIL import Image, ImageDraw, ImageFont
    d = L.d
    S = 22  # pixel / unit
    span = d['maxX'] - d['minX']
    seg = span / rows
    y_top, y_bot = max(d['maxY'] - 7, G + 9), d['deathY'] - 1
    hpx = int((y_top - y_bot) * S) + 40
    wpx = int(seg * S) + 60
    img = Image.new('RGB', (wpx, hpx * rows), (24, 28, 40))
    dr = ImageDraw.Draw(img)
    try:
        font = ImageFont.truetype('arial.ttf', 11)
        fontb = ImageFont.truetype('arialbd.ttf', 13)
    except OSError:
        font = fontb = ImageFont.load_default()

    for row in range(rows):
        x_off = d['minX'] + row * seg
        oy = row * hpx

        def P(x, y):
            return (30 + (x - x_off) * S, oy + 20 + (y_top - y) * S)

        def rect(x0, y0, x1, y1, fill, outline=None):
            a, b = P(x0, y1), P(x1, y0)
            dr.rectangle([a[0], a[1], b[0], b[1]], fill=fill, outline=outline)

        rect(x_off, y_bot, x_off + seg, d['deathY'], (60, 10, 10))  # vùng chết
        rect(d['arenaMinX'], G, d['arenaMaxX'], min(G + 8, y_top), (70, 30, 40))  # đấu trường
        for t in d['terrain']:
            y0 = max(t['bottom'], y_bot)
            if t['type'] == 'ladder':
                rect(t['x0'], y0, t['x1'], t['top'], (110, 80, 40), (200, 160, 90))
            elif t['type'] == 'wall':
                rect(t['x0'], y0, t['x1'], t['top'], (70, 75, 90))
            elif t['type'] == 'platform':
                rect(t['x0'], y0, t['x1'], t['top'], (120, 95, 60), (200, 170, 110))
            else:
                rect(t['x0'], y0, t['x1'], t['top'], (55, 60, 75))
                rect(t['x0'], t['top'] - 0.15, t['x1'], t['top'], (150, 160, 175))
        for x0 in (d['arenaMinX'] - ARENA_PILLAR, d['arenaMaxX']):  # cột đá (vẽ ở thế đã trồi)
            rect(x0, G, x0 + ARENA_PILLAR, min(d['maxY'], y_top), (95, 90, 100), (150, 140, 150))
        for p in d['placements']:
            k, x, y = p['key'], p['x'], p['y'] + p['h']
            c = COLORS.get(k, (255, 255, 255))
            if k == 'CrumblePlatform':
                rect(x - 1, y - 0.3, x + 1, y, c)
                continue
            if k == 'Gate':
                rect(x - 0.5, y, x + 0.5, y + 3, None, c)
            elif k == 'Pendulum':
                hx, hy = P(x, y)
                L_ = p['length'] or 2.5
                for ang in (-60, 0, 60):
                    import math
                    ex, ey = P(x + math.sin(math.radians(ang)) * L_, y - math.cos(math.radians(ang)) * L_)
                    dr.line([hx, hy, ex, ey], fill=c if ang == 0 else (120, 100, 0), width=2)
                    dr.ellipse([ex - 8, ey - 8, ex + 8, ey + 8], outline=c)
            elif k == 'Spider':
                sx, sy = P(x, y)
                dr.line([sx, sy, sx, sy - 6 * S / 3], fill=(200, 200, 200))
            px, py = P(x, y)
            rad = 5
            enemy = k in ('Spider', 'Shieldbearer', 'Bomber', 'Exploder', 'MeleeEnemy', 'Axeman', 'Knight', 'Stalker')
            if k == 'Spider':  # treo ngược: thân dưới gốc
                dr.rectangle([px - 6, py, px + 6, py + 22], fill=c)
            elif enemy:
                dr.rectangle([px - 6, py - 30, px + 6, py], fill=c)
            else:
                dr.ellipse([px - rad, py - 2 * rad, px + rad, py], fill=c)
            label = SHORT.get(k, k[:3])
            if p['eliteChance'] > 0 or p['forceElite']:
                label += '!' if p['forceElite'] else '?'
            if p['phase']:
                label += ' %.1f' % p['phase']
            dr.text((px - 8, py - (44 if enemy else 26)), label, fill=c, font=font)
        sx, sy = P(d['startX'], d['startY'])
        dr.polygon([(sx, sy - 34), (sx + 14, sy - 26), (sx, sy - 18)], fill=(80, 255, 80))
        dr.text((sx - 10, sy - 50), 'START', fill=(80, 255, 80), font=fontb)
        ex, ey = P(d['exitX'], d['exitY'])
        dr.rectangle([ex - 12, ey - 60, ex + 12, ey], outline=(255, 255, 255), width=2)
        dr.text((ex - 14, ey - 76), 'EXIT', fill=(255, 255, 255), font=fontb)
        for bx, text in L.beats:
            if x_off <= bx <= x_off + seg:
                tx, ty = P(bx, y_top)
                dr.text((tx - 20, oy + 4), text, fill=(255, 230, 120), font=fontb)
        # thước x
        for gx in range(int(x_off // 10 * 10), int(x_off + seg) + 1, 10):
            if gx < x_off:
                continue
            tx, ty = P(gx, y_bot)
            dr.line([tx, ty - 6, tx, ty], fill=(160, 160, 160))
            dr.text((tx - 8, ty - 18), str(gx), fill=(160, 160, 160), font=font)
    dr.text((10, hpx * rows - 16), '%s — %s  (1 ô = 1 unit = %dpx; xám = cột đá đấu trường; nâu = bệ một chiều; đỏ đậm = vùng chết)' %
            (d['title'], d['subtitle'], S), fill=(200, 200, 200), font=font)
    img.save(path)


KEYS = {'Crate', 'Pot', 'ExplosiveBarrel', 'SpikeTrap', 'Pendulum', 'CrumblePlatform', 'ArrowTurret', 'BowTarget',
        'Gate', 'CheckpointShrine', 'HealthPickup', 'Spider', 'Shieldbearer', 'Bomber', 'Exploder', 'MeleeEnemy',
        'Axeman', 'Knight', 'Stalker', 'Imp'}


def main():
    ok = True
    os.makedirs(OUT_JSON, exist_ok=True)
    os.makedirs(OUT_DOC, exist_ok=True)
    print('Tầm nhảy: v=%.0f g=%.2f => đỉnh %.3f (bậc tối đa %.1f); xa cùng độ cao %.2f (hố tối đa %.1f); '
          'xa khi lên %.1f: %.2f (tin %.0f%%)' % (JUMP_SPEED, GRAVITY, JUMP_APEX, MAX_STEP, jump_reach(0), MAX_JUMP_GAP,
                                               MAX_STEP, jump_reach(MAX_STEP), REACH_MARGIN * 100))
    for L in (level1(), level2()):
        errs = validate(L.d, KEYS)
        if L.teach:
            errs += check_intro(L)
        for e in errs:
            print('[%s] %s' % (L.d['id'], e))
        ok = ok and not errs
        with open(os.path.join(OUT_JSON, L.d['id'] + '.json'), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(L.d, f, ensure_ascii=False, indent=1)
            f.write('\n')
        render(L, os.path.join(OUT_DOC, L.d['id'] + '_preview.png'))
        n = len(L.d['placements'])
        print('%s: %d terrain, %d placements, %.0f units, arena %.0f..%.0f (%.0fu), errors=%d' % (
            L.d['id'], len(L.d['terrain']), n, L.d['maxX'] - L.d['minX'], L.d['arenaMinX'], L.d['arenaMaxX'],
            L.d['arenaMaxX'] - L.d['arenaMinX'], len(errs)))
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main())
