"""Sinh Assets/Resources/Levels/Level1.json + Level2.json và ảnh preview Docs/levels/Level*_preview.png.

Chạy:  python -I -B Docs/levels/build_levels.py            (từ thư mục gốc project)
Toạ độ world của Unity. G = mặt sàn chuẩn (-2.27, trùng sàn đấu trường boss trong SampleScene).
Trong file này độ cao viết tương đối so với G (h=2 nghĩa là y = G + 2).
Luật thiết kế kiểm ở đây (bản Python của LevelLayout.Validate) + EditMode test LevelLayoutTests.
"""
import json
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


def r(v):
    return round(v + 0.0, 3)


class Level:
    def __init__(self, lid, title, subtitle, next_scene, final, boss, arena, min_x, max_x, max_h, theme=''):
        self.d = dict(id=lid, title=title, subtitle=subtitle, nextScene=next_scene, finalLevel=final, boss=boss,
                      arenaMinX=arena[0], arenaMaxX=arena[1], startX=0, startY=G, exitX=0, exitY=G,
                      deathY=r(G - 3.73), minX=min_x, maxX=max_x, minY=r(G - 3.93), maxY=r(G + max_h),
                      theme=theme, terrain=[], placements=[])
        self.beats = []  # (x, chữ) cho preview + doc

    # ---- terrain ----
    def ground(self, x0, x1, h=0.0, assist=''):
        self.d['terrain'].append(dict(type='ground', x0=x0, x1=x1, top=r(G + h), bottom=DEEP, assist=assist))

    def block(self, x0, x1, top_h, bottom_h, kind='block'):
        self.d['terrain'].append(dict(type=kind, x0=x0, x1=x1, top=r(G + top_h), bottom=r(G + bottom_h), assist=''))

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
# LEVEL 1 — "Ruined Outpost": dạy từng thứ riêng lẻ -> ghép đôi -> Demon
# ======================================================================
def level1():
    L = Level('Level1', 'LEVEL 1', 'Ruined Outpost', 'Level2', False, 'Demon', (30.5, 41.5),
              min_x=-152.0, max_x=47.5, max_h=16.3)
    L.start(-148)
    # --- nền chính ---
    L.ground(-152, -136)
    L.ground(-136, -128, 1.2)          # bậc đầu tiên (nhảy lên)
    L.ground(-128, -126)
    #                                    hố 1: -126..-123.5 (2.5)
    L.ground(-123.5, -57)
    #                                    hố 2: -57..-49 (8) + 2 bục sụp
    L.ground(-49, -41)
    L.ground(-41, -38, 1.0)
    L.ground(-38, -31, 2.0)            # gờ của Lính ném bom
    L.ground(-31, -22)
    #                                    hố 3: -22..-19.5 (2.5)
    L.ground(-19.5, 47.5)              # tới hết đấu trường Demon (30.5..41.5) + cổng ra

    # A. Khởi động: thùng / hũ (đập vỡ, rơi bình máu)
    L.beat(-146, 'A thùng/hũ')
    L.put('Pot', -144)
    L.put('Crate', -142.5)
    L.put('Pot', -141)
    L.put('Crate', -132, on=1.2)
    L.beat(-132, 'B bậc + hố')
    # C. Gai đơn -> cặp gai lệch nhịp
    L.beat(-117, 'C gai')
    L.put('SpikeTrap', -117)
    L.put('SpikeTrap', -111.5)
    L.put('SpikeTrap', -110.5, phase=1.4)
    # D. Lính thường đầu tiên
    L.beat(-103, 'D lính')
    L.put('MeleeEnemy', -103, elite=0)
    L.put('Pot', -100)
    # E. Rìu con lắc đơn
    L.beat(-95, 'E rìu')
    L.put('Pendulum', -95, h=3.4)
    L.block(-96.2, -93.8, 3.8, 3.4)    # xà treo rìu
    L.put('CheckpointShrine', -89)
    L.beat(-89, 'CP1')
    # F. Thùng nổ: dụ 2 lính đi qua thùng rồi đập / bắn
    L.beat(-81, 'F thùng nổ')
    L.put('ExplosiveBarrel', -81)
    L.put('MeleeEnemy', -78, elite=0)
    L.put('MeleeEnemy', -76.5, elite=0)
    # G. Nhện trần dưới mái thấp
    L.beat(-70, 'G nhện')
    L.block(-74, -66, 5.0, 3.4)
    L.put('Spider', -70, h=3.0, elite=0)
    L.put('Pot', -67)
    # H. Khiên thủ
    L.beat(-62, 'H khiên thủ')
    L.put('Shieldbearer', -62, elite=0)
    # I. Hố + bục sụp
    L.beat(-53, 'I bục sụp')
    L.put('CrumblePlatform', -54.6, on=0.2)
    L.put('CrumblePlatform', -51.4, on=0.2)
    L.put('CheckpointShrine', -45.5)
    L.beat(-45.5, 'CP2')
    # J. Lính ném bom trên gờ cao
    L.beat(-35, 'J ném bom')
    L.put('Bomber', -34, on=2.0, elite=0)
    L.put('Pot', -36.5, on=2.0)
    # K. Lính tự nổ (dụ xuống hố 3 được)
    L.beat(-26, 'K tự nổ')
    L.put('Exploder', -25, elite=0)
    # --- GHÉP ĐÔI ---
    L.beat(-13, 'P1 gai+lính')
    L.put('SpikeTrap', -15)
    L.put('MeleeEnemy', -13, elite=0.1)
    L.put('SpikeTrap', -11, phase=1.0)
    L.beat(-4.5, 'P2 khiên+thùng nổ')
    L.put('Shieldbearer', -5, elite=0.1)
    L.put('ExplosiveBarrel', -3.8)
    L.put('Pot', -1)
    L.beat(4.5, 'P3 rìu+nhện')
    L.put('Pendulum', 3, h=3.4)
    L.put('Spider', 6.5, h=3.0, elite=0.1)
    L.block(1.8, 7.7, 3.8, 3.4)        # mái thấp: điểm treo rìu + chỗ nhện bám
    L.beat(11, 'P4 bom+tự nổ')
    L.block(11, 15, 2.2, 1.6)          # bục nổi cho Lính ném bom
    L.put('Bomber', 13, on=2.2, elite=0.1)
    L.put('Exploder', 9.5, elite=0.1)
    # Thưởng phụ: thang lên gờ cao, 2 bình máu + hũ
    L.beat(19.5, 'S thưởng (thang)')
    L.ladder(17, 0, 5.5)
    L.block(17.5, 23, 4.5, 3.9)
    L.put('HealthPickup', 19.5, on=4.5, h=0.5)
    L.put('HealthPickup', 21, on=4.5, h=0.5)
    L.put('Pot', 22.3, on=4.5)
    # Trước boss
    L.put('Pot', 25)
    L.put('CheckpointShrine', 27.5)
    L.beat(27.5, 'CP3')
    L.beat(36, 'BOSS Demon')
    L.exit(44)
    L.beat(44, 'EXIT')
    return L


# ======================================================================
# LEVEL 2 — "Fortress Ascent": ghép nhiều thứ + leo cao + câu đố bia/cổng -> Unmaker
# ======================================================================
def level2():
    L = Level('Level2', 'LEVEL 2', 'Fortress Ascent', 'Level1', True, 'Unmaker', (42.5, 52.3),
              min_x=-192.0, max_x=57.5, max_h=18.3, theme='L2')
    L.start(-188)
    # --- nền chính ---
    L.ground(-192, -162)
    L.ground(-162, -150, 6.0, assist='ladder')   # tháp: leo thang
    L.ground(-150, -120)
    L.ground(-120, -96, 7.0, assist='walljump')  # cao nguyên: bật tường giữa trụ treo và vách
    L.ground(-96, -88)
    #                                              hố dài -88..-74 (14) + 4 bục sụp
    L.ground(-74, -10)
    #                                              hố -10..-7.5 (2.5)
    L.ground(-7.5, 57.5)

    # A. Khởi động
    L.beat(-184, 'A hũ + Axeman')
    L.put('Pot', -184)
    L.put('Crate', -182.8)
    L.put('Axeman', -175, elite=0.1)
    L.beat(-170, 'B gai sóng')
    L.put('SpikeTrap', -170.4)
    L.put('SpikeTrap', -169.4, phase=0.5)
    L.put('SpikeTrap', -168.4, phase=1.0)
    # C. Tháp: leo thang trong lúc bị ném bom
    L.beat(-158, 'C tháp thang + bom')
    L.ladder(-162.6, 0, 7.0)
    L.put('Bomber', -155, on=6.0, elite=0.15)
    L.put('Pot', -151.5, on=6.0)
    # D. Câu đố cổng 1 (dạy): bia trên cao bên trái cổng
    L.beat(-141, 'D bia/cổng 1')
    L.put('MeleeEnemy', -145, elite=0.15)
    L.put('BowTarget', -142, h=4.6, links=['gate1'])
    L.block(-142.6, -141.4, 4.6, 4.2)  # gờ đỡ bia (không lơ lửng)
    L.put('Gate', -138, pid='gate1')
    L.block(-138.5, -137.5, 18.3, 3.0)           # tường trên cổng (không nhảy qua được)
    L.put('CheckpointShrine', -134)
    L.beat(-134, 'CP1')
    L.put('SpikeTrap', -131)
    L.put('SpikeTrap', -129.8, phase=0.5)
    L.put('SpikeTrap', -128.6, phase=1.0)
    # E. Giếng bật tường lên cao nguyên
    L.beat(-122, 'E bật tường')
    L.block(-125, -123, 7.0, 2.2)                # trụ treo (đi dưới được), cách vách 3
    L.put('Pot', -117, on=7.0)
    L.beat(-110, 'F khiên + bom')
    L.put('Shieldbearer', -112, on=7.0, elite=0.2)
    L.put('Bomber', -105, on=7.0, elite=0.2)
    L.put('SpikeTrap', -100, on=7.0)
    L.put('SpikeTrap', -99, on=7.0, phase=1.4)
    # G. Nhảy xuống, rìu, hố dài với bục sụp + tháp tên bắn ngang
    L.beat(-90, 'G rìu')
    L.put('Pendulum', -90, h=3.4)
    L.block(-91.2, -88.8, 3.8, 3.4)    # xà treo rìu
    L.beat(-81, 'H bục sụp + tháp tên')
    for x in (-86.2, -83.0, -79.8, -76.6):
        L.put('CrumblePlatform', x, on=0.4)
    L.put('ArrowTurret', -72.5, facing=-1)
    L.put('CheckpointShrine', -66)
    L.beat(-66, 'CP2')
    # I. Câu đố cổng 2: leo thang lên gờ, bắn bia nằm trên mái che (dưới đất bị mái chặn)
    L.beat(-57, 'I gờ + gai + tự nổ')
    L.ladder(-60.5, 0, 5.0)
    L.block(-60, -55, 4.0, 3.4)                  # gờ bắn
    for x, ph in ((-57.5, 0.0), (-56.5, 0.6), (-55.5, 1.2), (-52, 0.3), (-51, 1.7)):
        L.put('SpikeTrap', x, phase=ph)
    L.put('Exploder', -49, elite=0.2)
    L.block(-50, -46, 5.0, 4.4)                  # mái che bia
    L.put('BowTarget', -48, on=5.0, h=0.8, links=['gate2'])
    L.block(-48.3, -47.7, 5.8, 5.0)    # bệ đỡ bia trên mái
    L.put('ArrowTurret', -45.5, facing=-1)
    L.put('Gate', -44, pid='gate2')
    L.block(-44.5, -43.5, 18.3, 3.0)
    L.beat(-44, 'cổng 2')
    # J. Chuỗi thùng nổ sau cổng
    L.beat(-37, 'J thùng nổ chuỗi')
    L.put('ExplosiveBarrel', -38.5)
    L.put('ExplosiveBarrel', -37.8)
    L.put('Shieldbearer', -36.5, elite=0.2)
    L.put('MeleeEnemy', -35, elite=0.2)
    # K. Hầm nhện + đường bí mật trên mái hầm
    L.beat(-31, 'S bí mật: thang -> bậc -> mái')
    L.ladder(-32.6, 0, 3.8)                      # thang sát bậc nổi
    L.block(-32, -29, 3.0, 2.4)                  # bậc nổi
    L.block(-28, -14, 5.0, 3.3)                  # mái hầm
    L.put('HealthPickup', -24, on=5.0, h=0.5)
    L.put('HealthPickup', -22.5, on=5.0, h=0.5)
    L.put('Crate', -19, on=5.0)
    L.put('Pot', -17, on=5.0)
    L.beat(-21, 'K hầm nhện')
    L.put('Spider', -24, h=3.0, elite=0.2)
    L.put('Pot', -20)
    L.put('Spider', -18, h=3.0, elite=0.2)
    L.put('Exploder', -15.5, elite=0.2)
    # L. Đoạn cuối: rìu đôi lệch nửa nhịp, tinh anh, ném bom trên bục, Stalker, Axeman
    L.beat(-2.5, 'L rìu đôi')
    L.put('Pendulum', -5, h=3.4)
    L.put('Pendulum', 0, h=3.4, phase=1.58)
    L.block(-6.2, 1.2, 3.8, 3.4)       # xà chung cho rìu đôi
    L.beat(6, 'Knight tinh anh')
    L.put('Knight', 6, force_elite=True)
    L.block(10, 14, 2.4, 1.8)
    L.put('Bomber', 12, on=2.4, elite=0.3)
    L.put('Stalker', 18, elite=0.25)
    L.put('Axeman', 24, elite=0.25)
    L.put('Pot', 27)
    L.put('Crate', 28.2)
    L.put('Pot', 35)
    L.put('Pot', 36.2)
    L.put('CheckpointShrine', 39)
    L.beat(39, 'CP3')
    L.beat(47, 'BOSS Unmaker')
    L.exit(54.5)
    L.beat(54.5, 'EXIT')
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
    if d['exitX'] <= d['arenaMaxX']:
        e.append('exit trước đấu trường')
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
        if d['arenaMinX'] - 0.5 < p['x'] < d['arenaMaxX'] + 0.5:
            e.append('%s trong đấu trường' % p['key'])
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
    y_top, y_bot = d['maxY'] - 7, d['deathY'] - 1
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
        rect(d['arenaMinX'], G, d['arenaMaxX'], G + 8, (70, 30, 40))  # đấu trường
        for t in d['terrain']:
            y0 = max(t['bottom'], y_bot)
            if t['type'] == 'ladder':
                rect(t['x0'], y0, t['x1'], t['top'], (110, 80, 40), (200, 160, 90))
            elif t['type'] == 'wall':
                rect(t['x0'], y0, t['x1'], t['top'], (70, 75, 90))
            else:
                rect(t['x0'], y0, t['x1'], t['top'], (55, 60, 75))
                rect(t['x0'], t['top'] - 0.15, t['x1'], t['top'], (150, 160, 175))
        for x in (d['arenaMinX'], d['arenaMaxX']):
            rect(x - 0.2, G, x + 0.2, G + 8, (200, 40, 60))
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
    dr.text((10, hpx * rows - 16), '%s — %s  (1 ô = 1 unit = %dpx; vạch đỏ = tường đấu trường; đỏ đậm = vùng chết)' %
            (d['title'], d['subtitle'], S), fill=(200, 200, 200), font=font)
    img.save(path)


KEYS = {'Crate', 'Pot', 'ExplosiveBarrel', 'SpikeTrap', 'Pendulum', 'CrumblePlatform', 'ArrowTurret', 'BowTarget',
        'Gate', 'CheckpointShrine', 'HealthPickup', 'Spider', 'Shieldbearer', 'Bomber', 'Exploder', 'MeleeEnemy',
        'Axeman', 'Knight', 'Stalker', 'Imp'}


def main():
    ok = True
    os.makedirs(OUT_JSON, exist_ok=True)
    os.makedirs(OUT_DOC, exist_ok=True)
    for L in (level1(), level2()):
        errs = validate(L.d, KEYS)
        for e in errs:
            print('[%s] %s' % (L.d['id'], e))
        ok = ok and not errs
        with open(os.path.join(OUT_JSON, L.d['id'] + '.json'), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(L.d, f, ensure_ascii=False, indent=1)
            f.write('\n')
        render(L, os.path.join(OUT_DOC, L.d['id'] + '_preview.png'))
        n = len(L.d['placements'])
        print('%s: %d terrain, %d placements, %.0f units, errors=%d' % (L.d['id'], len(L.d['terrain']), n,
                                                                      L.d['maxX'] - L.d['minX'], len(errs)))
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main())
