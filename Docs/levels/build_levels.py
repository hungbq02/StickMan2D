"""Sinh Assets/Resources/Levels/Level1..8.json và ảnh preview Docs/levels/Level*_preview.png.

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
ENEMY_KEYS = {'MeleeEnemy', 'Axeman', 'Knight', 'Stalker', 'Imp', 'Spider', 'Shieldbearer', 'Bomber', 'Exploder',
              'AshWraith', 'CinderAcolyte', 'MagmaBurrower'}
FLYING_KEYS = {'AshWraith'}  # quái bay (EN-20): đặt được trên vực (y = độ cao tham chiếu), không xét nền / mép / bẫy / tầm với
EDGE_CLEAR = 2.0      # quái cách mép rơi (hố / mép bục) tối thiểu
HAZARD_CLEAR = 2.0    # quái cách vùng nguy hiểm của bẫy tối thiểu
PENDULUM_REACH = math.sin(math.radians(60))  # rìu con lắc: × độ dài xích (biên độ 60°) + bladeRadius 0.55
SHOULDER = 1.2        # điểm bắn cung so với chân
BOW_RANGE = 10.0      # tầm bắn tin được để mở bia
TARGET_RADIUS = 0.3   # collider bia (BowTarget.prefab)
NO_REACH_KEYS = {'BowTarget', 'Gate', 'Pendulum', 'ArrowTurret', 'SpikeTrap', 'CrumblePlatform'}  # đồ không cần player đứng tới
INTRO_RADIUS = 4.5    # Level1: lần đầu gặp mỗi mối nguy => không có mối nguy loại khác trong bán kính này
INTRO_KEYS = ENEMY_KEYS | {'SpikeTrap', 'Pendulum', 'ArrowTurret', 'ExplosiveBarrel'}
CP_SPACING = 55.0     # điểm hồi sinh liền nhau (start, các đền) cách nhau tối đa — chết không mất quá ~1 đoạn
CP_PER_UNITS = 50.0   # số đền tối đa = max(3, dài màn // 50): màn dài được thêm đền, màn ngắn giữ ≤ 3


def max_checkpoints(d):
    return max(3, int((d['maxX'] - d['minX']) // CP_PER_UNITS))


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
    # boss_tier: bậc boss (1 = gốc, 2 = máu ×1.5 / damage ×1.25 ... — LevelLayout.BossHealthMultiplier); reward_gear: bộ trao khi hạ boss lần đầu
    # coin_mult: xu quái rơi × hệ số (EC-01, LootTable.CoinMultiplier) — tăng dần để màn sau đủ xu nâng cấp bộ (100n xu)
    def __init__(self, lid, title, subtitle, next_scene, final, boss, arena, min_x, max_x, max_h, theme='', boss_tier=1, reward_gear='',
                 coin_mult=1.0):
        self.d = dict(id=lid, title=title, subtitle=subtitle, nextScene=next_scene, finalLevel=final, boss=boss,
                      bossTier=boss_tier, rewardGear=reward_gear, coinMultiplier=coin_mult,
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
              min_x=-60.0, max_x=65.0, max_h=10.0, coin_mult=1.5)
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
# LEVEL 2 — "Fortress Ascent" (~165u): ghép các thứ Level 1 đã dạy + quái nặng (Knight thường làm mini-boss) + leo cao (thang, bật tường, bệ một chiều)
# + 1 câu đố bia/cổng (bắn từ đỉnh tháp) -> đấu trường Unmaker 20u
# ======================================================================
def level2():
    L = Level('Level2', 'LEVEL 2', 'Fortress Ascent', 'Level3', False, 'Unmaker', (42.5, 62.5),
              min_x=-96.0, max_x=68.5, max_h=18.3, theme='L2', coin_mult=2.0)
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
    # J. Knight thường (mini-boss 220 máu), 2 tầng bệ một chiều có Lính ném bom, Stalker cạnh thùng nổ, Axeman
    #    (LV-06: bỏ ép tinh anh — Knight tinh anh 550 máu / đòn 36 nặng hơn boss Demon 450 của Level1, gặp khi player
    #    mới có ~25 xu; mini-boss tinh anh để Level3 / Level4)
    L.beat(10, 'J Knight (mini-boss)')
    L.put('Knight', 10, elite=0)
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
# LEVEL 3 — "Twilight Ramparts" (~248u ≈ 1.5× Level2): 4 đoạn, 4 đền, 2 câu đố bia/cổng, leo thang / bật tường / bệ 2 tầng,
# rìu đôi lệch nhịp trên cao nguyên, hầm 2 nhện, hố 11u bục sụp + tháp tên, Stalker ép tinh anh -> đấu trường Demon 20u
# ======================================================================
def level3():
    L = Level('Level3', 'LEVEL 3', 'Twilight Ramparts', 'Level4', False, 'Demon', (72.0, 92.0),
              min_x=-150.0, max_x=98.0, max_h=14.0, theme='L3', boss_tier=2, coin_mult=3.0)
    L.start(-148)
    # --- nền chính ---
    L.ground(-150, -130)
    L.ground(-130, -118, 5.0, assist='ladder')    # tháp canh: leo thang, Lính ném bom trên đỉnh
    L.ground(-118, -108, 2.0)                     # bậc xuống
    #                                               hố -108..-105.5 (2.5)
    L.ground(-105.5, -50)                         # 2 tầng + câu đố 1 + chân giếng bật tường
    L.ground(-50, -24, 7.0, assist='walljump')    # cao nguyên (bật tường giữa trụ treo và vách) + rìu đôi ở cuối
    L.ground(-24, -2)                             # hầm 2 nhện
    #                                               hố -2..9 (11) + 3 bục sụp, tháp tên bắn ngang
    L.ground(9, 98)                               # tinh anh, 2 tầng, câu đố 2, đoạn cuối, đấu trường Demon, cổng ra

    # ---- ĐOẠN 1: khởi động -> tháp thang -> hố ----
    L.beat(-144, 'A hũ + lính')
    L.put('Pot', -145.5)
    L.put('Crate', -144.3)
    L.put('MeleeEnemy', -139, elite=0.2)   # LV-06: mở màn 3 nhỉnh hơn mở màn 2 (0.15)
    L.put('SpikeTrap', -135)
    L.put('SpikeTrap', -134, phase=1.4)
    L.beat(-125, 'B tháp thang + bom')
    L.ladder(-130.6, 0, 5.8)
    L.put('Bomber', -124, on=5.0, elite=0.2)
    L.put('Pot', -120, on=5.0)
    # LV-06: Axeman trên bậc xuống — đoạn 1 chỉ có 2 quái, Level3 nhẹ quái hơn Level2 (dip)
    L.put('Axeman', -114, on=2.0, elite=0.2)
    L.put('Crate', -112, on=2.0)
    L.put('CheckpointShrine', -100)
    L.beat(-100, 'CP1')
    # ---- ĐOẠN 2: 2 tầng (gai sóng dưới bệ) -> Khiên thủ + TNT -> câu đố 1 (bia trên mái, bắn từ bệ cao) ----
    L.beat(-94, 'C gai sóng / bệ trên')
    L.platform(-97, -91, 2.0)
    L.put('Pot', -92, on=2.0)
    for i, x in enumerate((-96, -95, -94, -93)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.beat(-85, 'D khiên + TNT')
    L.put('Shieldbearer', -85, elite=0.2)
    L.put('ExplosiveBarrel', -83.8)
    L.beat(-72, 'E bệ + bom -> bia 1')
    L.platform(-78, -75, 1.8)
    L.platform(-75.5, -70.5, 3.6)
    L.put('Bomber', -73, on=3.6, elite=0.2)
    L.block(-68, -64, 5.4, 4.8)                   # mái: dưới đất bị mái che, chỉ bắn được từ bệ 3.6
    L.put('BowTarget', -66, on=5.4, h=0.6, links=['gate1'])
    L.put('SpikeTrap', -67)
    L.put('SpikeTrap', -65, phase=1.4)
    L.put('ArrowTurret', -63.6, facing=-1)
    L.put('Gate', -62.5, pid='gate1')
    L.block(-63, -62, 14.0, 3.0)                  # tường trên cổng
    L.put('Pot', -58.5)
    # LV-06: Axeman giữ chân giếng bật tường (đoạn 2 chỉ có khiên + bom; đánh xong mới leo)
    L.beat(-58, 'Axeman chân giếng')
    L.put('Axeman', -58, elite=0.2)
    # ---- ĐOẠN 3: bật tường lên cao nguyên (đền + nhện dưới mái) -> cầu rìu đôi -> hầm 2 nhện + tự nổ ----
    L.beat(-52, 'F bật tường')
    L.block(-55, -53, 7.0, 2.2)                   # trụ treo, cách vách 3
    L.put('CheckpointShrine', -45.5, on=7.0)
    L.beat(-45.5, 'CP2')
    L.block(-43, -37, 10.6, 10.3)                 # mái thấp trên cao nguyên
    L.put('Spider', -40, on=7.0, h=3.0, elite=0.2)
    L.put('Pot', -37.5, on=7.0)
    L.beat(-29, 'G rìu đôi')
    # rìu đôi lệch nửa chu kỳ trên cao nguyên (xà cao 10.8: từ cao nguyên không nhảy lên xà để đi tắt được)
    for x, ph in ((-31.0, 0.0), (-26.5, 1.58)):
        L.put('Pendulum', x, on=7.0, h=3.4, phase=ph)
        L.block(x - 1.2, x + 1.2, 7.0 + 3.8, 7.0 + 3.4)  # xà treo rìu
    L.beat(-15, 'H hầm 2 nhện')
    L.ladder(-20.5, 0, 5.0)                       # thang lên mái hầm (thưởng)
    L.block(-20, -9, 4.5, 3.3)                    # mái hầm
    L.put('HealthPickup', -14.5, on=4.5, h=0.5)
    L.put('Spider', -17, h=3.0, elite=0.2)
    L.put('Spider', -12, h=3.0, elite=0.2)
    L.put('Exploder', -7, elite=0.2)
    L.put('ArrowTurret', -3.5, facing=1)          # mép trái hố, bắn theo lưng lúc nhảy bục sụp (phá trước khi qua)
    # ---- ĐOẠN 4: hố 11 + 3 bục sụp, tháp tên sau lưng -> đền -> Stalker tinh anh -> 2 tầng -> câu đố 2 (thang lên gờ) -> cuối ----
    L.beat(3, 'I bục sụp + tháp tên')
    for x in (0.0, 3.4, 6.8):
        L.put('CrumblePlatform', x, on=0.4)
    L.put('CheckpointShrine', 9.5)
    L.beat(9.5, 'CP3')
    L.beat(20, 'J Stalker tinh anh')
    L.put('Stalker', 20, force_elite=True)
    L.put('Pot', 24.5)
    L.put('Crate', 25.7)
    L.beat(33, 'K 2 tầng + khiên')
    L.platform(27, 31, 1.8)
    L.put('Pot', 29, on=1.8)
    L.platform(30.5, 37.5, 3.6)
    L.put('Bomber', 34, on=3.6, elite=0.3)
    L.put('Shieldbearer', 34, elite=0.3)
    L.put('ExplosiveBarrel', 35.2)
    L.beat(46, 'L thang lên gờ -> bia 2')
    L.ladder(40.6, 0, 4.5)
    L.block(41, 44, 4.0, 3.4)                     # gờ bắn (lên bằng thang, đi dưới được)
    L.block(46, 50, 5.6, 5.0)                     # mái che bia 2
    L.put('BowTarget', 48, on=5.6, h=0.6, links=['gate2'])
    L.put('SpikeTrap', 47)
    L.put('SpikeTrap', 49, phase=1.4)
    L.put('ArrowTurret', 50.4, facing=-1)
    L.put('Gate', 51.5, pid='gate2')
    L.block(51, 52, 14.0, 3.0)
    L.beat(58, 'M Knight + lính')
    L.put('Knight', 57.5, elite=0.3)
    L.put('MeleeEnemy', 61, elite=0.3)
    L.put('CheckpointShrine', 64)
    L.beat(64, 'CP4')
    L.put('Pot', 66.5)
    L.put('Crate', 67.7)
    L.beat(82, 'BOSS Demon (cột đá)')
    L.exit(95)
    L.beat(95, 'EXIT')
    return L


# ======================================================================
# LEVEL 4 — "Crimson Keep" (~298u ≈ 1.8× Level2): 5 đoạn, 5 đền, khó nhất — tường thành leo bằng bệ, rìu + nhện,
# câu đố bia dưới tháp tên, giếng bật tường + thảm gai dưới bục sụp, hố 14u, Knight ép tinh anh, câu đố 2 -> đấu trường Unmaker
# ======================================================================
def level4():
    L = Level('Level4', 'LEVEL 4', 'Crimson Keep', 'Level5', False, 'Unmaker', (90.0, 110.0),
              min_x=-180.0, max_x=118.0, max_h=16.0, theme='L4', reward_gear='void', coin_mult=4.0)
    L.start(-178)
    # --- nền chính ---
    L.ground(-180, -130)                          # khởi động + tường thành (khối đặc leo bằng bệ)
    #                                               hố -130..-127.5 (2.5)
    L.ground(-127.5, -62)                         # rìu + nhện, câu đố 1, chân giếng
    L.ground(-62, -46, 7.0, assist='walljump')    # cao nguyên
    L.ground(-46, -34)                            # thảm gai dưới bục sụp
    L.ground(-34, -22, 2.0)                       # gờ: khiên + bom
    L.ground(-22, -6)                             # hầm 2 nhện + tự nổ
    #                                               hố -6..8 (14) + 4 bục sụp
    L.ground(8, 12)
    L.ground(12, 24, 2.0)                         # gờ Lính ném bom (tháp tên bên dưới)
    L.ground(24, 118)                             # Knight, 2 tầng, câu đố 2, đoạn cuối, đấu trường Unmaker, cổng ra

    # ---- ĐOẠN 1: Axeman + gai sóng 4 -> leo tường thành bằng 2 bệ (khiên + TNT + bom trên đỉnh) ----
    L.beat(-170, 'A hũ + Axeman')
    L.put('Pot', -175)
    L.put('Crate', -173.8)
    L.put('Axeman', -167, elite=0.3)
    L.beat(-160, 'B gai sóng 4')
    for i, x in enumerate((-161, -160, -159, -158)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.beat(-143, 'C tường thành')
    L.platform(-154, -150.5, 1.8)
    L.platform(-151, -148, 3.6)
    L.block(-148, -136, 5.4, 0.0)                 # tường thành đặc: lên từ bệ, nhảy xuống phía sau
    L.put('Shieldbearer', -144, on=5.4, elite=0.3)
    L.put('ExplosiveBarrel', -142.8, on=5.4)
    L.put('Bomber', -139.5, on=5.4, elite=0.3)
    L.put('Pot', -133)
    L.put('CheckpointShrine', -126)
    L.beat(-126, 'CP1')
    # ---- ĐOẠN 2: tự nổ -> rìu -> hầm nhện -> câu đố 1 (bia trên mái, tháp tên trên mái bắn vào bệ) ----
    L.put('Exploder', -118, elite=0.3)
    L.beat(-112, 'D rìu + nhện')
    L.put('Pendulum', -112, h=3.4)
    L.block(-113.2, -110.8, 3.8, 3.4)
    L.block(-108, -102, 4.6, 3.3)                 # mái hầm
    L.put('Spider', -105, h=3.0, elite=0.3)
    L.beat(-92, 'E bệ dưới tháp tên -> bia 1')
    L.put('MeleeEnemy', -100.5, elite=0.35)
    L.platform(-99, -95, 1.8)
    L.platform(-95.5, -90.5, 3.6)
    L.block(-88, -84, 5.4, 4.8)                   # mái che bia
    L.put('BowTarget', -86.5, on=5.4, h=0.6, links=['gate1'])
    L.put('ArrowTurret', -84.6, on=5.4, facing=-1)  # trên mái: bắn vào bệ 3.6 lúc ngắm bia
    L.put('SpikeTrap', -87)
    L.put('SpikeTrap', -85, phase=1.4)
    L.put('Gate', -82.5, pid='gate1')
    L.block(-83, -82, 16.0, 3.0)
    L.put('CheckpointShrine', -78)
    L.beat(-78, 'CP2')
    # ---- ĐOẠN 3: bật tường lên cao nguyên (Stalker + TNT) -> bục sụp trên thảm gai -> gờ khiên + bom ----
    L.beat(-66, 'F bật tường')
    L.block(-67, -65, 7.0, 2.2)
    L.put('Pot', -60, on=7.0)
    L.beat(-53, 'G Stalker + TNT')
    L.put('Stalker', -54, on=7.0, elite=0.3)
    L.put('ExplosiveBarrel', -52.2, on=7.0)
    L.put('HealthPickup', -47.5, on=7.0, h=0.5)
    L.beat(-40, 'H bục sụp / thảm gai')
    for x in (-43.0, -40.0, -37.0):
        L.put('CrumblePlatform', x, on=4.0)
    for i, x in enumerate((-43, -42, -41, -40, -39, -38, -37)):
        L.put('SpikeTrap', x, phase=0.6 * i)
    L.beat(-31, 'I gờ khiên + bom')
    L.put('Shieldbearer', -31, on=2.0, elite=0.35)
    L.put('Bomber', -27, on=2.0, elite=0.35)
    L.put('CheckpointShrine', -24, on=2.0)
    L.beat(-24, 'CP3')
    # ---- ĐOẠN 4: hầm 2 nhện + tự nổ -> hố 14 + 4 bục sụp, tháp tên + Lính ném bom trên gờ ----
    L.beat(-15, 'J hầm 2 nhện + tự nổ')
    L.ladder(-20.5, 0, 4.8)
    L.block(-20, -11, 4.3, 3.3)
    L.put('Pot', -15.5, on=4.3)
    L.put('Spider', -18, h=3.0, elite=0.35)
    L.put('Spider', -13.5, h=3.0, elite=0.35)
    L.put('Exploder', -9, elite=0.35)
    L.beat(1, 'K hố 14 bục sụp')
    for x in (-4.4, -1.1, 2.2, 5.5):
        L.put('CrumblePlatform', x, on=0.4)
    L.put('ArrowTurret', 10.5, facing=-1)
    L.put('Bomber', 18, on=2.0, elite=0.4)
    L.put('Pot', 22, on=2.0)
    L.put('CheckpointShrine', 26.5)
    L.beat(26.5, 'CP4')
    # ---- ĐOẠN 5: Knight ép tinh anh -> 2 tầng (bom trên, Axeman + TNT dưới) -> câu đố 2 (thang lên gờ) -> Stalker + tự nổ ----
    L.beat(34, 'L Knight tinh anh')
    L.put('Knight', 34, force_elite=True)
    L.beat(42, 'M 2 tầng')
    L.platform(37, 41, 1.8)
    L.put('Pot', 39, on=1.8)
    L.platform(40.5, 46.5, 3.6)
    L.put('Bomber', 43.5, on=3.6, elite=0.4)
    L.put('Axeman', 43, elite=0.35)
    L.put('ExplosiveBarrel', 44.5)
    L.beat(54, 'N thang lên gờ -> bia 2')
    L.ladder(49.6, 0, 4.5)
    L.block(50, 53, 4.0, 3.4)
    L.block(55, 59, 5.6, 5.0)
    L.put('BowTarget', 57, on=5.6, h=0.6, links=['gate2'])
    L.put('SpikeTrap', 56)
    L.put('SpikeTrap', 58, phase=1.4)
    L.put('ArrowTurret', 59.4, facing=-1)
    L.put('Gate', 60.5, pid='gate2')
    L.block(60, 61, 16.0, 3.0)
    L.beat(68, 'O Stalker + tự nổ')
    L.put('Stalker', 66, elite=0.4)
    L.put('Exploder', 71, elite=0.4)
    L.put('SpikeTrap', 74)
    L.put('SpikeTrap', 75, phase=1.4)
    L.put('CheckpointShrine', 80)
    L.beat(80, 'CP5')
    L.put('Pot', 82.5)
    L.put('Crate', 83.7)
    L.beat(100, 'BOSS Unmaker (cột đá)')
    L.exit(114)
    L.beat(114, 'EXIT')
    return L


# ======================================================================
# LEVEL 5 — "Ashen Mines" (~310u, Act II mở đầu, sau Void): 6 đoạn, 6 đền — miệng mỏ bậc thang (tháp tên + bom trên đỉnh,
# 2 bậc xuống), hầm sập (2 nhện + cặp tự nổ dưới trần thấp, mái có bình máu), câu đố 1 bắn bia bên kia vực,
# giếng mỏ 2 tầng (thang lên 7 -> bật tường lên 13), cầu bục sụp leo dần lên gờ, cặp Axeman (1 ép tinh anh),
# câu đố 2 bắn từ đỉnh đống quặng lên bia trên silo treo, đường ray 3 rìu -> đấu trường Demon bậc 3
# ======================================================================
def level5():
    L = Level('Level5', 'LEVEL 5', 'Ashen Mines', 'Level6', False, 'Demon', (92.0, 112.0),
              min_x=-190.0, max_x=120.0, max_h=16.0, theme='L2', boss_tier=3, coin_mult=5.0)
    L.start(-188)
    # --- nền chính ---
    L.ground(-190, -168)
    L.ground(-168, -163, 2.0)                     # miệng mỏ: bậc lên
    L.ground(-163, -158, 4.0)
    L.ground(-158, -150, 6.0)                     # đỉnh miệng mỏ: Lính ném bom + tháp tên
    L.ground(-150, -145, 4.0)                     # bậc xuống
    L.ground(-145, -140, 2.0)
    L.ground(-140, -100)                          # đền 1, hầm sập, gai sóng
    #                                               vực -100..-92 (8) + 2 bục sụp
    L.ground(-92, -74, 2.0)                       # bia + cổng 1, đền 2
    L.ground(-74, -64, 7.0, assist='ladder')      # giếng mỏ tầng 1 (thang)
    L.ground(-64, -50, 13.0, assist='walljump')   # giếng mỏ tầng 2 (bật tường)
    L.ground(-50, -44, 10.0)                      # bậc xuống
    L.ground(-44, -36, 7.0)
    L.ground(-36, -24, 3.0)                       # đền 3 + rìu
    L.ground(-24, -16)                            # khiên + TNT trước vực
    #                                               vực -16..-2 (14) + 4 bục sụp leo dần
    L.ground(-2, 8, 4.0)                          # gờ bên kia vực: bom + tháp tên
    L.ground(8, 30)                               # đền 4, cặp Axeman
    L.ground(30, 34, 2.0)                         # đống quặng (bậc)
    L.ground(34, 38, 4.0)
    L.ground(38, 120)                             # silo + câu đố 2, đường ray rìu, đấu trường Demon, cổng ra

    # ---- ĐOẠN 1: Axeman + gai sóng -> miệng mỏ bậc thang (bom + tháp tên trên đỉnh) ----
    L.beat(-182, 'A hũ + Axeman')
    L.put('Pot', -185)
    L.put('Crate', -183.8)
    L.put('Axeman', -177, elite=0.35)
    L.beat(-171, 'B gai sóng 3')
    for i, x in enumerate((-172, -171, -170)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.beat(-154, 'C miệng mỏ: bom + tháp tên')
    L.put('Bomber', -154, on=6.0, elite=0.35)
    L.put('ArrowTurret', -151.5, on=6.0, facing=-1)   # bắn xuống bậc lên
    L.put('CheckpointShrine', -136)
    L.beat(-136, 'CP1')
    # ---- ĐOẠN 2: khiên + TNT -> hầm sập (2 nhện, cặp tự nổ, TNT) -> gai sóng -> câu đố 1 (bia bên kia vực) ----
    L.put('Shieldbearer', -131, elite=0.35)
    L.put('ExplosiveBarrel', -129.8)
    L.beat(-116, 'D hầm sập: nhện + cặp tự nổ')
    L.ladder(-126.6, 0, 5.0)                      # thang lên mái hầm (thưởng)
    L.block(-126, -106, 4.4, 3.3)                 # mái hầm (trần thấp)
    L.put('HealthPickup', -116, on=4.4, h=0.5)
    L.put('Pot', -109, on=4.4)
    L.put('Spider', -122, h=3.0, elite=0.35)
    L.put('SpikeTrap', -119)
    L.put('Spider', -116, h=3.0, elite=0.35)
    L.put('Exploder', -111, elite=0.4)
    L.put('Exploder', -108.5, elite=0.4)
    L.put('ExplosiveBarrel', -105.5)
    for i, x in enumerate((-104, -103, -102)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.beat(-94, 'E bia bên kia vực / cổng 1')
    for x in (-97.5, -94.5):
        L.put('CrumblePlatform', x, on=0.4)
    L.put('BowTarget', -91.3, on=2.0, h=1.5, links=['gate1'])   # bắn từ mép vực trước khi nhảy
    L.put('ArrowTurret', -89, on=2.0, facing=-1)                # bắn vào bục sụp
    L.put('Gate', -86.5, on=2.0, pid='gate1')
    L.block(-87, -86, 16.0, 5.0)                  # tường trên cổng
    L.put('CheckpointShrine', -84, on=2.0)
    L.beat(-84, 'CP2')
    # ---- ĐOẠN 3: Stalker -> giếng mỏ 2 tầng (thang -> bật tường, bom 2 tầng, tháp tên trên đỉnh) -> bậc xuống ----
    L.put('Stalker', -80, on=2.0, elite=0.4)
    L.beat(-70, 'F giếng mỏ: thang + bật tường')
    L.ladder(-74.6, 2.0, 7.8)
    L.put('Bomber', -71, on=7.0, elite=0.4)
    L.block(-69, -67, 13.0, 9.2)                  # trụ treo bật tường, cách vách 3
    L.put('Pot', -61, on=13.0)
    L.put('Bomber', -57, on=13.0, elite=0.4)
    L.put('ArrowTurret', -51.6, on=13.0, facing=-1)
    L.beat(-46, 'G bậc xuống: gai + tự nổ')
    L.put('SpikeTrap', -47.5, on=10.0)
    L.put('SpikeTrap', -46.5, on=10.0, phase=1.4)
    L.put('Exploder', -40, on=7.0, elite=0.4)
    L.put('CheckpointShrine', -33, on=3.0)
    L.beat(-33, 'CP3')
    # ---- ĐOẠN 4: rìu trên gờ -> khiên + TNT -> vực 14 với 4 bục sụp leo dần (bom + tháp tên trên gờ bên kia) ----
    L.put('Pendulum', -28.5, on=3.0, h=3.4)
    L.block(-29.7, -27.3, 3.0 + 3.8, 3.0 + 3.4)   # xà treo rìu
    L.beat(-20, 'H khiên + TNT')
    L.put('Shieldbearer', -20, elite=0.4)
    L.put('ExplosiveBarrel', -18.8)
    for x, on in ((-14.0, 0.4), (-10.8, 1.2), (-7.6, 2.0), (-4.4, 2.8)):
        L.put('CrumblePlatform', x, on=on)
    L.beat(-9, 'I bục sụp leo dần + hồn tro')
    L.put('AshWraith', -9, on=3.0, elite=0.4)          # lượn trên vực, lao vào bục sụp
    L.put('Bomber', 3, on=4.0, elite=0.4)
    L.put('ArrowTurret', 6.3, on=4.0, facing=-1)
    # ---- ĐOẠN 5: tự nổ + gai -> cặp Axeman (1 ép tinh anh) -> câu đố 2 (đống quặng -> bia trên silo treo) ----
    L.put('Exploder', 11, elite=0.4)
    L.put('SpikeTrap', 13.5)
    L.put('SpikeTrap', 14.5, phase=1.4)
    L.put('CheckpointShrine', 18)
    L.beat(18, 'CP4')
    L.beat(25.5, 'J cặp Axeman (tinh anh)')
    L.put('Axeman', 24, force_elite=True)
    L.put('Axeman', 27.6, elite=0.45)
    L.put('CinderAcolyte', 29.3, elite=0.45)           # pháp sư sau cặp Axeman: che khiên
    L.beat(36, 'K đống quặng -> bia trên silo')
    L.put('SpikeTrap', 31, on=2.0)
    L.put('SpikeTrap', 32.5, on=2.0, phase=1.4)
    L.put('Bomber', 36, on=4.0, elite=0.45)
    L.put('MagmaBurrower', 40, elite=0.45)             # sâu độn thổ dưới silo
    L.block(42, 46, 6.0, 2.2)                     # silo treo (đi dưới được): chỉ bắn thấy bia từ đỉnh đống quặng
    L.put('BowTarget', 44, on=6.0, h=0.6, links=['gate2'])
    L.put('SpikeTrap', 43)
    L.put('SpikeTrap', 45, phase=1.4)
    L.put('Gate', 50, pid='gate2')
    L.block(49.5, 50.5, 16.0, 3.0)
    L.put('CheckpointShrine', 53)
    L.beat(53, 'CP5')
    # ---- ĐOẠN 6: Knight + TNT -> đường ray 3 rìu (gai giữa) -> nhện dưới mái + Stalker ----
    L.beat(58, 'L Knight + TNT')
    L.put('Knight', 58, elite=0.45)
    L.put('ExplosiveBarrel', 59.3)
    L.beat(66, 'M 2 rìu + gai')
    for x, ph in ((64.5, 0.0), (69.0, 1.58)):
        L.put('Pendulum', x, h=3.4, phase=ph)
        L.block(x - 1.2, x + 1.2, 3.8, 3.4)       # xà treo rìu
    L.put('SpikeTrap', 66.8, phase=0.8)
    L.beat(76, 'N nhện + Stalker')
    L.block(73, 78, 4.4, 3.3)
    L.put('Spider', 75.5, h=3.0, elite=0.45)
    L.put('Stalker', 79.5, elite=0.45)
    L.put('CheckpointShrine', 82)
    L.beat(82, 'CP6')
    L.put('Pot', 84.5)
    L.put('Crate', 85.7)
    L.beat(102, 'BOSS Demon bậc 3 (cột đá)')
    L.exit(116)
    L.beat(116, 'EXIT')
    return L


# ======================================================================
# LEVEL 6 — "Drowned Aqueduct" (~330u): 6 đoạn, 6 đền — vòm cầu dẫn (lối dưới có 2 nhện treo,
# lối trên bệ có Stalker), cầu bục sụp giữa 2 tháp tên bắn chéo, kênh nước lên bằng bậc trung gian (assist 'stairs')
# + câu đố 1, hành lang 3 rìu lệch 1/3 chu kỳ, bãi ngập gai đi trên bệ một chiều, cầu dẫn cao (thang) gãy nhịp có
# bục sụp, Knight ép tinh anh giữa 2 tháp tên, câu đố 2 bắn bia qua dưới xà rìu -> đấu trường Unmaker bậc 2
# ======================================================================
def level6():
    L = Level('Level6', 'LEVEL 6', 'Drowned Aqueduct', 'Level7', False, 'Unmaker', (92.0, 112.0),
              min_x=-210.0, max_x=120.0, max_h=16.0, theme='L3', boss_tier=2, coin_mult=6.0)
    L.start(-208)
    # --- nền chính ---
    L.ground(-210, -153)                          # khởi động, vòm cầu dẫn, đền 1
    #                                               vực -153..-140 (13) + 4 bục sụp, 2 tháp tên bắn chéo
    L.ground(-140, -135)
    L.ground(-135, -121, 4.0, assist='stairs')    # kênh nước: lên bằng bệ trung gian 2.0
    L.ground(-121, -66)                           # câu đố 1, đền 2, hành lang 3 rìu, bãi ngập gai
    L.ground(-66, -40, 7.0, assist='ladder')      # cầu dẫn cao (thang)
    #                                               nhịp gãy -40..-30 (10) + 3 bục sụp trên cao
    L.ground(-30, -20, 7.0)
    L.ground(-20, -14, 5.0)                       # bậc xuống
    L.ground(-14, -8, 3.0)
    L.ground(-8, 120)                             # Knight + 2 tháp tên, hầm nhện, câu đố 2, 2 tầng, đấu trường Unmaker, cổng ra

    # ---- ĐOẠN 1: lính + gai sóng 4 -> khiên -> vòm cầu dẫn (2 nhện dưới, Stalker trên bệ) ----
    L.beat(-202, 'A hũ + lính')
    L.put('Pot', -205)
    L.put('Crate', -203.8)
    L.put('MeleeEnemy', -198, elite=0.4)
    L.beat(-191.5, 'B gai sóng 4')
    for i, x in enumerate((-193, -192, -191, -190)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.put('Shieldbearer', -185.5, elite=0.4)
    L.beat(-172, 'C vòm cầu dẫn: nhện dưới / Stalker trên')
    L.platform(-182, -179, 1.8)
    L.platform(-179.5, -165, 3.6)                 # lối trên (bệ một chiều dài), lối dưới có nhện treo dưới bệ
    L.put('Spider', -176, h=3.0, elite=0.4)
    L.put('Spider', -170, h=3.0, elite=0.4)
    L.put('Stalker', -172.5, on=3.6, elite=0.4)
    L.put('Pot', -167, on=3.6)
    L.put('CheckpointShrine', -160)
    L.beat(-160, 'CP1')
    # ---- ĐOẠN 2: cầu bục sụp giữa 2 tháp tên bắn chéo -> bậc trung gian lên kênh (bom) -> câu đố 1 (bia trên mái) ----
    L.beat(-147, 'D bục sụp + tháp tên chéo')
    L.put('ArrowTurret', -155, facing=1)          # bờ trái bắn sang phải (theo lưng)
    for x in (-151.0, -147.8, -144.6, -141.4):
        L.put('CrumblePlatform', x, on=0.4)
    L.put('ArrowTurret', -139, facing=-1)         # bờ phải bắn sang trái (trước mặt)
    L.beat(-128, 'E kênh nước + bom')
    L.platform(-137.5, -135.2, 2.0)               # bậc trung gian lên kênh
    L.put('Bomber', -128, on=4.0, elite=0.45)
    L.put('Pot', -123, on=4.0)
    L.beat(-119, 'F bia trên mái (bắn từ kênh) / cổng 1')
    L.block(-118, -114, 5.6, 5.0)                 # mái che bia: dưới đất bị chặn, chỉ bắn từ cuối kênh
    L.put('BowTarget', -116, on=5.6, h=0.6, links=['gate1'])
    L.put('SpikeTrap', -117)
    L.put('SpikeTrap', -115, phase=1.4)
    L.put('Shieldbearer', -111, elite=0.45)
    L.put('ExplosiveBarrel', -109.8)
    L.put('Gate', -108, pid='gate1')
    L.block(-108.5, -107.5, 16.0, 3.0)
    L.put('CheckpointShrine', -105.5)
    L.beat(-105.5, 'CP2')
    # ---- ĐOẠN 3: hành lang 3 rìu lệch 1/3 chu kỳ -> Stalker -> bãi ngập gai (đi trên 3 bệ một chiều) -> thang lên cầu dẫn ----
    L.beat(-93, 'G hành lang 3 rìu')
    L.block(-98.2, -87.8, 3.8, 3.4)               # dầm cầu dẫn treo 3 rìu
    for x, ph in ((-97.0, 0.0), (-93.0, 1.06), (-89.0, 2.11)):
        L.put('Pendulum', x, h=3.4, phase=ph)
    L.put('Stalker', -82, elite=0.45)
    L.put('MagmaBurrower', -102, elite=0.45)            # sâu độn thổ trước hành lang rìu
    L.beat(-74.5, 'H bãi ngập gai / bệ')
    for i, x in enumerate((-78, -77, -76, -75, -74, -73, -72, -71)):
        L.put('SpikeTrap', x, phase=0.4 * i)
    L.platform(-79, -76.5, 1.8)
    L.platform(-75.5, -73, 1.8)
    L.platform(-72, -69.5, 1.8)
    L.ladder(-66.6, 0, 7.8)
    L.put('CheckpointShrine', -60, on=7.0)
    L.beat(-60, 'CP3')
    # ---- ĐOẠN 4: cầu dẫn cao (Stalker, nhện dưới mái) -> nhịp gãy 3 bục sụp -> bom -> bậc xuống (Stalker) ----
    L.put('Stalker', -54, on=7.0, elite=0.45)
    L.beat(-47.5, 'I nhện trên cầu dẫn')
    L.block(-50, -45, 10.6, 10.3)
    L.put('Spider', -47.5, on=7.0, h=3.0, elite=0.45)
    L.beat(-35, 'J nhịp gãy: bục sụp trên cao')
    for x in (-38.0, -35.0, -32.0):
        L.put('CrumblePlatform', x, on=7.4)
    L.put('Bomber', -25, on=7.0, elite=0.45)
    L.put('AshWraith', -35, on=7.0, elite=0.45)         # hồn tro lượn trên cầu gãy (bục sụp)
    L.put('Stalker', -11, on=3.0, elite=0.45)
    L.put('CheckpointShrine', -6)
    L.beat(-6, 'CP4')
    # ---- ĐOẠN 5: Knight ép tinh anh giữa 2 tháp tên + TNT -> hầm nhện (lính, cặp tự nổ) -> câu đố 2 (bia sau rìu) ----
    L.beat(8, 'K Knight tinh anh + tháp tên chéo')
    L.put('ArrowTurret', 0, facing=1)
    L.put('Knight', 8, force_elite=True)
    L.put('ExplosiveBarrel', 9.2)
    L.put('ArrowTurret', 16, facing=-1)
    L.beat(24, 'L hầm nhện + tự nổ')
    L.ladder(19.4, 0, 5.0)
    L.block(20, 28, 4.4, 3.3)
    L.put('HealthPickup', 24, on=4.4, h=0.5)
    L.put('Spider', 22, h=3.0, elite=0.5)
    L.put('MeleeEnemy', 25.5, elite=0.5)
    L.put('Exploder', 30.5, elite=0.5)
    L.put('Exploder', 33, elite=0.5)
    L.beat(36.5, 'M bia sau rìu / cổng 2')
    L.put('SpikeTrap', 36)
    L.put('Pendulum', 39, h=3.4)
    L.block(37.8, 40.2, 3.8, 3.4)
    L.put('SpikeTrap', 41.5, phase=1.4)
    L.put('BowTarget', 42.6, h=3.6, links=['gate2'])   # treo trên vách cổng, bắn qua dưới xà rìu
    L.put('Gate', 43.5, pid='gate2')
    L.block(43, 44, 16.0, 3.0)
    L.put('CheckpointShrine', 46)
    L.beat(46, 'CP5')
    # ---- ĐOẠN 6: cặp Axeman + gai -> lính -> 2 tầng (bom trên, TNT dưới) -> khiên ----
    L.beat(55, 'N cặp Axeman')
    L.put('Axeman', 51.5, elite=0.5)
    L.put('SpikeTrap', 54.5)
    L.put('Axeman', 58, elite=0.5)
    L.put('CinderAcolyte', 60, elite=0.5)              # pháp sư sau cặp Axeman
    L.put('MeleeEnemy', 62, elite=0.5)
    L.beat(68, 'O 2 tầng + bom')
    L.platform(63, 67, 1.8)
    L.put('Pot', 65, on=1.8)
    L.platform(66.5, 72.5, 3.6)
    L.put('Bomber', 69.5, on=3.6, elite=0.5)
    L.put('ExplosiveBarrel', 70)
    L.put('Shieldbearer', 76, elite=0.5)
    L.put('CheckpointShrine', 82)
    L.beat(82, 'CP6')
    L.put('Pot', 84.5)
    L.put('Crate', 85.7)
    L.beat(102, 'BOSS Unmaker bậc 2 (cột đá)')
    L.exit(116)
    L.beat(116, 'EXIT')
    return L


# ======================================================================
# LEVEL 7 — "Void Spire" (~300u): leo dọc 3 tầng (0 / 7–9 / 13), sàn chính đổi cao độ liên tục — 2 lần leo tháp
# (thang 0 -> 7, bật tường 7 -> 13), cầu gãy bục sụp ở độ cao 9 và 13 có tháp tên bắn vào, câu đố 1 bắn từ bậc trên
# xuống bia trên khối treo, câu đố 2 leo 3 bệ một chiều để bắn qua mái, Knight ép tinh anh, lần leo thứ 3 (thang lên 7,
# rìu trên gờ 5) -> đấu trường Unmaker bậc 3
# ======================================================================
def level7():
    L = Level('Level7', 'LEVEL 7', 'Void Spire', 'Level8', False, 'Unmaker', (92.0, 112.0),
              min_x=-180.0, max_x=120.0, max_h=18.0, theme='L3', boss_tier=3, coin_mult=6.5)
    L.start(-178)
    # --- nền chính ---
    L.ground(-180, -152)                          # chân tháp: hũ, Stalker, gai sóng, khiên
    L.ground(-152, -140, 7.0, assist='ladder')    # tháp 1 tầng 2 (thang)
    L.ground(-140, -126, 13.0, assist='walljump') # tháp 1 đỉnh (bật tường): đền 1
    L.ground(-126, -120, 11.0)                    # bậc xuống
    L.ground(-120, -100, 9.0)                     # hành lang tầng 2: nhện, khiên, tự nổ
    #                                               cầu gãy -100..-90 (10) ở độ cao 9 + 3 bục sụp
    L.ground(-90, -80, 9.0)                       # tháp tên + đền 2
    L.ground(-80, -72, 6.0)                       # bậc xuống (bom): chỗ bắn bia 1
    L.ground(-72, -68, 3.0)
    L.ground(-68, -44)                            # khối treo + bia 1, cổng 1, đền 3
    L.ground(-44, -34, 7.0, assist='ladder')      # tháp 2 tầng 2 (thang)
    L.ground(-34, -22, 13.0, assist='walljump')   # tháp 2 đỉnh (bật tường)
    #                                               cầu gãy -22..-14 (8) ở độ cao 13 + 2 bục sụp
    L.ground(-14, -8, 11.0)                       # tháp tên
    L.ground(-8, -2, 8.0)                         # đền 4
    L.ground(-2, 4, 5.0)                          # bậc xuống
    L.ground(4, 10, 3.0)
    L.ground(10, 54)                              # Knight tinh anh, nhện, câu đố 2 (3 bệ + mái), đền 5
    L.ground(54, 62, 7.0, assist='ladder')        # tháp 3 (thang)
    L.ground(62, 70, 5.0)                         # gờ rìu
    L.ground(70, 76, 3.0)
    L.ground(76, 120)                             # đền 6, đấu trường Unmaker, cổng ra

    # ---- ĐOẠN 1: hũ, Stalker -> gai sóng 3 -> khiên -> tháp 1: thang lên 7 (bom) -> bật tường lên 13 ----
    L.beat(-172, 'A hũ + Stalker')
    L.put('Pot', -175)
    L.put('Crate', -173.8)
    L.put('Stalker', -170, elite=0.4)
    L.beat(-164, 'B gai sóng 3')
    for i, x in enumerate((-165, -164, -163)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.put('Shieldbearer', -158, elite=0.4)
    L.beat(-149, 'C tháp 1: thang + bật tường')
    L.ladder(-152.6, 0, 7.8)
    L.put('Bomber', -149, on=7.0, elite=0.4)
    L.block(-145, -143, 13.0, 9.2)                # trụ treo bật tường, cách vách 3
    L.put('CheckpointShrine', -137, on=13.0)
    L.beat(-137, 'CP1')
    # ---- ĐOẠN 2: Stalker trên đỉnh -> bậc xuống 11 / 9 -> hành lang tầng 2 (nhện dưới xà, khiên, tự nổ) -> cầu gãy ----
    L.put('Stalker', -130, on=13.0, elite=0.4)
    L.put('Pot', -128, on=13.0)
    L.beat(-114, 'D hành lang tầng 2')
    L.block(-118, -113, 12.6, 12.3)               # xà treo nhện
    L.put('Spider', -115.5, on=9.0, h=3.0, elite=0.4)
    L.put('Shieldbearer', -109, on=9.0, elite=0.45)
    L.put('ExplosiveBarrel', -107.8, on=9.0)
    L.put('Exploder', -104, on=9.0, elite=0.45)
    L.beat(-98, 'E cầu gãy cao 9 + tháp tên')
    for x in (-97.0, -94.0, -91.0):
        L.put('CrumblePlatform', x, on=9.4)
    L.put('ArrowTurret', -89.4, on=9.0, facing=-1)   # bắn vào bục sụp
    L.put('CheckpointShrine', -85, on=9.0)
    L.put('AshWraith', -94, on=9.0, elite=0.5)          # hồn tro trên cầu gãy tầng 9
    L.beat(-85, 'CP2')
    # ---- ĐOẠN 3: bậc xuống 6 (bom) -> câu đố 1: bia trên khối treo, chỉ bắn thấy từ bậc 6 -> Axeman gác cổng ----
    L.put('Bomber', -76, on=6.0, elite=0.45)
    L.beat(-69, 'F bia trên khối treo / cổng 1')
    L.block(-66, -63, 6.0, 2.2)                   # khối treo (đi dưới được): dưới đất / bậc 3 bị che
    L.put('BowTarget', -64.5, on=6.0, h=0.6, links=['gate1'])
    L.put('SpikeTrap', -65.5)
    L.put('SpikeTrap', -63.5, phase=1.4)
    L.put('Axeman', -60.5, elite=0.45)
    L.put('Gate', -58, pid='gate1')
    L.block(-58.5, -57.5, 16.0, 3.0)
    L.put('CheckpointShrine', -54)
    L.beat(-54, 'CP3')
    # ---- ĐOẠN 4: khiên + TNT + tự nổ -> tháp 2: thang lên 7 (Stalker) -> bật tường lên 13 (bom) -> cầu gãy cao 13 ----
    L.beat(-49, 'G khiên + TNT + tự nổ')
    L.put('Shieldbearer', -51, elite=0.45)
    L.put('ExplosiveBarrel', -49.8)
    L.put('Exploder', -47, elite=0.45)
    L.beat(-38, 'H tháp 2: thang + bật tường')
    L.ladder(-44.6, 0, 7.8)
    L.put('Stalker', -41, on=7.0, elite=0.45)
    L.block(-39, -37, 13.0, 9.2)
    L.put('Bomber', -29, on=13.0, elite=0.45)
    L.put('HealthPickup', -25, on=13.0, h=0.5)
    L.beat(-18, 'I cầu gãy cao 13')
    for x in (-19.5, -16.5):
        L.put('CrumblePlatform', x, on=12.4)
    L.put('ArrowTurret', -13.4, on=11.0, facing=-1)
    L.put('CheckpointShrine', -5, on=8.0)
    L.beat(-5, 'CP4')
    # ---- ĐOẠN 5: tự nổ trên bậc -> Knight ép tinh anh + TNT -> Axeman -> nhện -> câu đố 2: leo 3 bệ, bắn qua mái ----
    L.put('Exploder', 1, on=5.0, elite=0.5)
    L.beat(16, 'J Knight tinh anh + TNT')
    L.put('Knight', 16, force_elite=True)
    L.put('ExplosiveBarrel', 17.2)
    L.put('Axeman', 21, elite=0.5)
    L.put('CinderAcolyte', 18.5, elite=0.5)            # pháp sư giữa Knight tinh anh và Axeman
    L.block(24, 29, 4.4, 3.3)
    L.put('Spider', 26.5, h=3.0, elite=0.5)
    L.beat(31, 'K 3 bệ, bắn qua mái / cổng 2')
    L.platform(30, 33, 1.8)
    L.platform(32, 36, 3.6)
    L.platform(35, 38, 5.4)
    L.put('Stalker', 34, on=3.6, elite=0.5)
    L.put('SpikeTrap', 36.5)
    L.put('SpikeTrap', 37.5, phase=1.4)
    L.block(38, 43.5, 4.2, 3.3)                   # mái thấp: dưới đất không bắn thấy bia
    L.put('Spider', 40.5, h=3.0, elite=0.5)
    L.put('BowTarget', 44, h=7.0, links=['gate2'])   # treo cao trên vách cổng
    L.put('Gate', 45, pid='gate2')
    L.block(44.5, 45.5, 16.0, 3.0)
    L.put('CheckpointShrine', 48)
    L.beat(48, 'CP5')
    # ---- ĐOẠN 6: khiên -> tháp 3: thang lên 7 (bom) -> gờ rìu 5 -> Axeman trên bậc 3 -> Knight ----
    L.put('Shieldbearer', 51, elite=0.5)
    L.beat(58, 'L tháp 3 + bom')
    L.ladder(53.4, 0, 7.8)
    L.put('Bomber', 58, on=7.0, elite=0.5)
    L.beat(66, 'M rìu trên gờ')
    L.put('Pendulum', 66, on=5.0, h=3.4)
    L.block(64.8, 67.2, 5.0 + 3.8, 5.0 + 3.4)
    L.put('Axeman', 73, on=3.0, elite=0.5)
    L.put('Knight', 79, elite=0.5)
    L.put('MagmaBurrower', 87, elite=0.5)              # sâu độn thổ trước đấu trường
    L.put('CheckpointShrine', 82)
    L.beat(82, 'CP6')
    L.put('Pot', 84.5)
    L.put('Crate', 85.7)
    L.beat(102, 'BOSS Unmaker bậc 3 (cột đá)')
    L.exit(116)
    L.beat(116, 'EXIT')
    return L


# ======================================================================
# LEVEL 8 — "Throne of Ash" (~340u, màn cuối Act II): 3 đoạn ôn tập Act II — mỏ tro (miệng mỏ bậc thang, hầm tự nổ
# + TNT, giếng thang + bật tường), cầu dẫn (vực bục sụp giữa 2 tháp tên chéo + câu đố 1, vòm nhện dưới bệ, hành lang
# 3 rìu), tháp (thang lên 9, bật tường lên 15, bục sụp xuống) -> mini-boss Knight ép tinh anh trong vòng gai ->
# câu đố 2 (bia trên "ngai" treo, leo 3 bệ) -> đấu trường Vua Tro (AshKing, EN-14) bậc 4
# ======================================================================
def level8():
    L = Level('Level8', 'LEVEL 8', 'Throne of Ash', 'Level1', True, 'AshKing', (92.0, 112.0),
              min_x=-220.0, max_x=120.0, max_h=18.0, theme='L4', boss_tier=4, coin_mult=7.0)
    L.start(-218)
    # --- nền chính ---
    L.ground(-220, -196)                          # khởi động, gai sóng
    L.ground(-196, -191, 2.0)                     # miệng mỏ: bậc lên
    L.ground(-191, -186, 4.0)
    L.ground(-186, -178, 6.0)                     # đỉnh miệng mỏ: bom + tháp tên
    L.ground(-178, -173, 4.0)
    L.ground(-173, -168, 2.0)
    L.ground(-168, -140)                          # đền 1, hầm tự nổ
    L.ground(-140, -130, 7.0, assist='ladder')    # giếng mỏ tầng 1 (thang)
    L.ground(-130, -118, 13.0, assist='walljump') # giếng mỏ tầng 2 (bật tường)
    L.ground(-118, -112, 10.0)                    # bậc xuống
    L.ground(-112, -106, 7.0)                     # đền 2
    L.ground(-106, -95, 3.0)                      # Stalker trước vực
    #                                               vực -95..-88 (7) + 2 bục sụp, 2 tháp tên chéo
    L.ground(-88, -30, 3.0)                       # câu đố 1, vòm nhện, đền 3, hành lang 3 rìu
    L.ground(-30, -20, 9.0, assist='ladder')      # tháp tầng 2 (thang)
    L.ground(-20, -8, 15.0, assist='walljump')    # tháp đỉnh (bật tường): đền 4
    L.ground(-8, -2, 12.0)                        # bậc xuống
    L.ground(-2, 4, 9.0)
    #                                               vực 4..11 ở độ cao 9 + 2 bục sụp xuống dần
    L.ground(11, 17, 6.0)                         # tháp tên
    L.ground(17, 23, 3.0)
    L.ground(23, 120)                             # đền 5, vòng gai mini-boss, câu đố 2, đền 6, đấu trường Demon, cổng ra

    # ---- ĐOẠN 1 (ôn mỏ tro): lính, gai sóng, Axeman -> miệng mỏ bậc thang (bom + tháp tên) ----
    L.beat(-212, 'A hũ + lính')
    L.put('Pot', -215)
    L.put('Crate', -213.8)
    L.put('MeleeEnemy', -211, elite=0.45)
    L.beat(-204, 'B gai sóng 3')
    for i, x in enumerate((-205, -204, -203)):
        L.put('SpikeTrap', x, phase=0.5 * i)
    L.put('Axeman', -199, elite=0.45)
    L.beat(-182, 'C miệng mỏ: bom + tháp tên')
    L.put('Bomber', -182, on=6.0, elite=0.45)
    L.put('ArrowTurret', -179.5, on=6.0, facing=-1)
    L.put('CheckpointShrine', -164)
    L.beat(-164, 'CP1')
    # ---- hầm sập: nhện + cặp tự nổ + TNT -> giếng mỏ: thang lên 7 -> bật tường lên 13 (bom) -> bậc xuống (tự nổ) ----
    L.beat(-151, 'D hầm: nhện + cặp tự nổ + TNT')
    L.ladder(-160.6, 0, 5.0)                      # thang lên mái hầm (thưởng)
    L.block(-160, -142, 4.4, 3.3)                 # mái hầm (trần thấp)
    L.put('HealthPickup', -151, on=4.4, h=0.5)
    L.put('Spider', -157, h=3.0, elite=0.45)
    L.put('Exploder', -152, elite=0.45)
    L.put('Exploder', -149.5, elite=0.45)
    L.put('Spider', -146, h=3.0, elite=0.45)
    L.put('ExplosiveBarrel', -144)
    L.beat(-135, 'E giếng mỏ: thang + bật tường')
    L.ladder(-140.6, 0, 7.8)
    L.block(-135, -133, 13.0, 9.2)                # trụ treo bật tường, cách vách 3
    L.put('Bomber', -124, on=13.0, elite=0.45)
    L.put('Exploder', -115, on=10.0, elite=0.45)
    L.put('CheckpointShrine', -110, on=7.0)
    L.beat(-110, 'CP2')
    # ---- ĐOẠN 2 (ôn cầu dẫn): Stalker -> vực bục sụp giữa 2 tháp tên chéo + câu đố 1 (bia bên kia vực) ----
    L.put('Stalker', -101, on=3.0, elite=0.5)
    L.beat(-92, 'F bục sụp + tháp tên chéo / bia bên kia vực')
    L.put('ArrowTurret', -97.5, on=3.0, facing=1)     # bờ trái bắn theo lưng
    for x in (-93.0, -90.0):
        L.put('CrumblePlatform', x, on=3.4)
    L.put('ArrowTurret', -87.4, on=3.0, facing=-1)    # bờ phải bắn trước mặt
    L.put('BowTarget', -85.8, on=3.0, h=1.5, links=['gate1'])   # bắn từ mép vực trước khi nhảy
    L.put('Gate', -83, on=3.0, pid='gate1')
    L.block(-83.5, -82.5, 16.0, 6.0)              # tường trên cổng
    # ---- vòm cầu dẫn: khiên -> 2 nhện dưới bệ một chiều, Stalker trên bệ -> đền 3 -> hành lang 3 rìu -> khiên + Axeman ----
    L.put('Shieldbearer', -80, on=3.0, elite=0.5)
    L.put('AshWraith', -91.5, on=3.0, elite=0.55)       # hồn tro trên vực bục sụp
    L.put('ExplosiveBarrel', -78.8, on=3.0)
    L.beat(-75, 'G vòm nhện + Stalker')
    L.platform(-78, -75.5, 4.8)
    L.platform(-76, -66, 6.6)
    L.put('Spider', -73, on=3.0, h=3.0, elite=0.5)
    L.put('Spider', -68.5, on=3.0, h=3.0, elite=0.5)
    L.put('Stalker', -71, on=6.6, elite=0.5)
    L.put('CheckpointShrine', -64, on=3.0)
    L.beat(-64, 'CP3')
    L.beat(-56.5, 'H hành lang 3 rìu')
    L.block(-61.7, -51.3, 3.0 + 3.8, 3.0 + 3.4)   # dầm treo 3 rìu
    for x, ph in ((-60.5, 0.0), (-56.5, 1.06), (-52.5, 2.11)):
        L.put('Pendulum', x, on=3.0, h=3.4, phase=ph)
    L.put('Shieldbearer', -46, on=3.0, elite=0.5)
    L.put('Axeman', -42, on=3.0, elite=0.5)
    L.put('MagmaBurrower', -38.5, on=3.0, elite=0.55)   # sâu độn thổ sau hành lang rìu
    # ---- ĐOẠN 3 (ôn tháp): lính -> thang lên 9 (Stalker) -> bật tường lên 15 (bom) -> bậc xuống -> bục sụp xuống dần ----
    L.put('MeleeEnemy', -35, on=3.0, elite=0.5)
    L.beat(-25, 'I tháp: thang + bật tường lên 15')
    L.ladder(-30.6, 3.0, 9.8)
    L.put('Stalker', -27.5, on=9.0, elite=0.5)
    L.block(-25, -23, 15.0, 11.2)                 # trụ treo bật tường
    L.put('Bomber', -16, on=15.0, elite=0.5)
    L.put('CheckpointShrine', -11, on=15.0)
    L.beat(-11, 'CP4')
    L.beat(7.5, 'J bục sụp xuống dần + tháp tên')
    L.put('CrumblePlatform', 6, on=8.4)
    L.put('CrumblePlatform', 9, on=7.6)
    L.put('AshWraith', 7.5, on=8.0, elite=0.55)         # hồn tro trên vực sau tháp
    L.put('Exploder', 13.5, on=6.0, elite=0.5)
    L.put('ArrowTurret', 16.4, on=6.0, facing=-1)
    L.put('CheckpointShrine', 28)
    L.beat(28, 'CP5')
    # ---- ĐOẠN 4: mini-boss — Knight ép tinh anh trên sàn bọc gai hai đầu ----
    L.beat(39, 'K MINI-BOSS Knight tinh anh (vòng gai)')
    L.put('SpikeTrap', 31)
    L.put('SpikeTrap', 32, phase=1.4)
    L.put('Knight', 39, force_elite=True)
    L.put('SpikeTrap', 46)
    L.put('SpikeTrap', 47, phase=1.4)
    # ---- ĐOẠN 5: câu đố 2 — leo 3 bệ (bom) bắn bia trên "ngai" treo -> Axeman, khiên, Knight ----
    L.beat(58, 'L 3 bệ -> bia trên ngai / cổng 2')
    L.platform(51, 54, 1.8)
    L.platform(53, 58, 3.6)
    L.platform(57, 59.5, 5.4)
    L.put('Bomber', 55.5, on=3.6, elite=0.55)
    L.block(60, 64, 7.0, 2.2)                     # "ngai" treo (đi dưới được): dưới đất bị chính khối che
    L.put('BowTarget', 62, on=7.0, h=0.6, links=['gate2'])
    L.put('SpikeTrap', 61)
    L.put('SpikeTrap', 63, phase=1.4)
    L.put('Gate', 68, pid='gate2')
    L.block(67.5, 68.5, 16.0, 3.0)
    L.beat(72, 'M Axeman, khiên, Knight')
    L.put('Axeman', 72, elite=0.55)
    L.put('Shieldbearer', 75, elite=0.55)
    L.put('Knight', 78, elite=0.55)
    L.put('CinderAcolyte', 80.5, elite=0.55)           # pháp sư sau Axeman / khiên / Knight
    L.put('CheckpointShrine', 82)
    L.beat(82, 'CP6')
    L.put('Pot', 84.5)
    L.put('Crate', 85.7)
    L.beat(102, 'BOSS AshKing bậc 4 (cột đá)')
    L.exit(116)
    L.beat(116, 'EXIT')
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
                   and t['top'] - lo['top'] <= MAX_STEP + 1e-3 and hi['top'] - t['top'] <= MAX_STEP + 1e-3 for t in d['terrain'])  # = StepEpsilon (C#)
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
        if p['key'] != 'CrumblePlatform' and p['key'] not in FLYING_KEYS and not support_at(d, p['x'], p['y']):
            e.append('%s x=%s y=%s không có nền' % (p['key'], p['x'], p['y']))
        if d['arenaMinX'] - ARENA_PILLAR - 0.5 < p['x'] < d['arenaMaxX'] + ARENA_PILLAR + 0.5:
            e.append('%s trong đấu trường / chỗ cột' % p['key'])
    cps = sorted(p['x'] for p in d['placements'] if p['key'] == 'CheckpointShrine')
    if not 2 <= len(cps) <= max_checkpoints(d):
        e.append('số checkpoint %d (2..%d)' % (len(cps), max_checkpoints(d)))
    for a, b in zip([d['startX']] + cps, cps):
        if b - a > CP_SPACING + 1e-3:
            e.append('checkpoint x=%s cách điểm hồi sinh trước %.1f > %.0f' % (b, b - a, CP_SPACING))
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
        if p['key'] in NO_REACH_KEYS or p['key'] in FLYING_KEYS:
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
        if p['key'] not in ENEMY_KEYS or p['key'] in FLYING_KEYS:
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
    'AshWraith': (200, 200, 220), 'CinderAcolyte': (220, 60, 60), 'MagmaBurrower': (255, 150, 40),
}
SHORT = {'Crate': 'Cr', 'Pot': 'Po', 'ExplosiveBarrel': 'TNT', 'SpikeTrap': '^', 'Pendulum': 'Axe', 'CrumblePlatform': '',
         'ArrowTurret': 'Tur', 'BowTarget': 'Tgt', 'Gate': 'Gate', 'CheckpointShrine': 'CP', 'HealthPickup': '+',
         'Spider': 'Spi', 'Shieldbearer': 'Shd', 'Bomber': 'Bmb', 'Exploder': 'Exp', 'MeleeEnemy': 'Mel',
         'Axeman': 'Axm', 'Knight': 'Kn*', 'Stalker': 'Stk', 'AshWraith': 'Wra', 'CinderAcolyte': 'Aco',
         'MagmaBurrower': 'Wrm'}


def render(L, path, rows=2):
    from PIL import Image, ImageDraw, ImageFont
    d = L.d
    S = 22  # pixel / unit
    span = d['maxX'] - d['minX']
    seg = span / rows
    # đỉnh khung = vật cao nhất (trừ tường trên cổng, cao tới biên) để màn nhiều tầng không tràn sang hàng trên
    feat = max([t['top'] for t in d['terrain'] if t['top'] < d['maxY'] - 0.01] + [p['y'] + p['h'] for p in d['placements']])
    y_top, y_bot = max(d['maxY'] - 7, G + 9, feat + 1.5), d['deathY'] - 1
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
            t = dict(t, top=min(t['top'], y_top + 20.0 / S))  # tường trên cổng: cắt ở mép hàng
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
        'Axeman', 'Knight', 'Stalker', 'Imp', 'AshWraith', 'CinderAcolyte', 'MagmaBurrower'}


def main():
    ok = True
    os.makedirs(OUT_JSON, exist_ok=True)
    os.makedirs(OUT_DOC, exist_ok=True)
    print('Tầm nhảy: v=%.0f g=%.2f => đỉnh %.3f (bậc tối đa %.1f); xa cùng độ cao %.2f (hố tối đa %.1f); '
          'xa khi lên %.1f: %.2f (tin %.0f%%)' % (JUMP_SPEED, GRAVITY, JUMP_APEX, MAX_STEP, jump_reach(0), MAX_JUMP_GAP,
                                               MAX_STEP, jump_reach(MAX_STEP), REACH_MARGIN * 100))
    for L in (level1(), level2(), level3(), level4(), level5(), level6(), level7(), level8()):
        errs = validate(L.d, KEYS)
        if L.teach:
            errs += check_intro(L)
        for e in errs:
            print('[%s] %s' % (L.d['id'], e))
        ok = ok and not errs
        with open(os.path.join(OUT_JSON, L.d['id'] + '.json'), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(L.d, f, ensure_ascii=False, indent=1)
            f.write('\n')
        render(L, os.path.join(OUT_DOC, L.d['id'] + '_preview.png'), rows=max(2, math.ceil((L.d['maxX'] - L.d['minX']) / 90)))
        n = len(L.d['placements'])
        print('%s: %d terrain, %d placements, %.0f units, arena %.0f..%.0f (%.0fu), errors=%d' % (
            L.d['id'], len(L.d['terrain']), n, L.d['maxX'] - L.d['minX'], L.d['arenaMinX'], L.d['arenaMaxX'],
            L.d['arenaMaxX'] - L.d['arenaMinX'], len(errs)))
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main())
