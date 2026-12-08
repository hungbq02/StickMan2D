# Vẽ sprite trang bị bằng code (EQ-02) theo đầu chuẩn R0 của frame player: nét viền INK dày = viền nhân vật.
# Mỗi sprite có tâm canvas = điểm neo (mũ: tâm đầu · giáp: trọng tâm thân · áo choàng: cổ), vẽ thẳng đứng, nhìn sang phải.
import math
from PIL import Image, ImageDraw
from gear_anchor import R0
SS = 4
T0 = 7.0          # nét viền nhân vật (px, frame 512)
INK = (17, 17, 17, 255)
SETS = {
    'iron':  dict(metal=(148, 154, 162), shade=(112, 118, 128), hi=(214, 218, 224), trim=(124, 80, 46), stud=(232, 232, 232), cloth=(132, 36, 40), cloth2=(96, 24, 30)),
    'ember': dict(metal=(58, 52, 60), shade=(38, 34, 40), hi=(104, 96, 106), trim=(44, 38, 44), stud=(255, 150, 40), cloth=(64, 30, 26), cloth2=(40, 18, 16), glow=(255, 122, 24)),
    'void':  dict(metal=(66, 34, 90), shade=(44, 20, 62), hi=(126, 84, 160), trim=(222, 178, 76), stud=(246, 60, 226), cloth=(52, 24, 72), cloth2=(32, 12, 46), glow=(246, 60, 226)),
}

class Canvas:
    def __init__(self, size):
        self.n = size; self.im = Image.new('RGBA', (size * SS, size * SS)); self.d = ImageDraw.Draw(self.im)
    def P(self, x, y): return (int(round((x + self.n / 2) * SS)), int(round((y + self.n / 2) * SS)))
    def W(self, w): return max(1, int(round(w * SS)))
    def poly(self, pts, fill, ow=T0):
        q = [self.P(*p) for p in pts]; self.d.polygon(q, fill=fill)
        if ow: self.d.line(q + [q[0]], fill=INK, width=self.W(ow), joint='curve')
    def line(self, pts, color, w):
        self.d.line([self.P(*p) for p in pts], fill=color, width=self.W(w), joint='curve')
    def circle(self, x, y, r, fill, ow=0):
        a, b = self.P(x - r, y - r), self.P(x + r, y + r); self.d.ellipse([a, b], fill=fill, outline=INK if ow else None, width=self.W(ow) if ow else 0)
    def done(self): return self.im.resize((self.n, self.n), Image.LANCZOS)

def arc(cx, cy, rx, ry, a0, a1, n=40):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

def helm(c, back=False):
    R = R0 + T0               # bán kính ngoài của đầu (kể cả viền)
    Rh = R + T0 * 0.55        # mũ ôm ngoài viền đầu
    cut = -R * 0.34           # mép dưới mũ: trên lông mày, không che mắt
    K = Canvas(int(Rh * 2 + 80))
    dome = arc(0, 0, Rh, Rh, 180 + math.degrees(math.asin(-cut / Rh)) * -1 + 0, 360 - math.degrees(math.asin(-cut / Rh)) * -1)
    # chỏm cầu: cung từ trái qua đỉnh sang phải, đáy là dây cung tại y=cut
    a = math.degrees(math.asin(cut / Rh))
    dome = arc(0, 0, Rh, Rh, 180 - a, 360 + a)
    K.poly(dome, c['metal'])
    # bóng đổ nửa sau + vệt sáng
    K.line(arc(0, 0, Rh - T0 * 1.6, Rh - T0 * 1.6, 200, 250, 20), c['hi'], T0 * 0.9)
    K.line(arc(0, 0, Rh - T0 * 1.3, Rh - T0 * 1.3, 290, 340, 20), c['shade'], T0 * 0.7)
    if 'glow' in c and c['trim'] != (222, 178, 76):     # ember: vết nứt phát sáng
        for x0, x1 in ((-0.55, -0.35), (-0.05, 0.12), (0.4, 0.3)):
            K.line([(Rh * x0, -Rh * 0.78), (Rh * (x0 + 0.1), -Rh * 0.5), (Rh * x1, -Rh * 0.28), (Rh * (x1 + 0.06), cut - T0)], c['glow'], T0 * 0.55)
    if c['trim'] == (222, 178, 76):                     # void: sống mũ vàng + rune
        K.line([(0, -Rh + T0 * 0.8), (0, cut - T0)], c['trim'], T0 * 0.8)
        K.poly([(-Rh * 0.45, -Rh * 0.42), (-Rh * 0.36, -Rh * 0.58), (-Rh * 0.27, -Rh * 0.42)], c['glow'], 0)
    # đai dưới mũ + đinh tán
    bw = T0 * 2.0
    band = [(-Rh - T0 * 0.3, cut - bw), (Rh + T0 * 0.3, cut - bw), (Rh + T0 * 0.3, cut + T0 * 0.4), (-Rh - T0 * 0.3, cut + T0 * 0.4)]
    K.poly(band, c['trim'], T0 * 0.8)
    for k in ((-0.6, -0.2, 0.2, 0.6) if back else (-0.62, -0.2, 0.22)):
        K.circle(Rh * k, cut - bw * 0.42, T0 * 0.42, c['stud'])
    if not back:            # lưỡi trai / tấm che mặt phía trước
        K.poly([(Rh * 0.42, cut - bw), (Rh + R * 0.48, cut - T0 * 0.2), (Rh + R * 0.42, cut + T0 * 1.25), (Rh * 0.42, cut + T0 * 0.4)], c['metal'], T0 * 0.85)
    if c.get('glow') and c['trim'] != (222, 178, 76):   # ember: chỏm lửa
        fx, fy = -Rh * 0.1, -Rh + T0 * 0.4
        K.poly([(fx - R * 0.22, fy + T0), (fx - R * 0.16, fy - R * 0.28), (fx - R * 0.04, fy - R * 0.1), (fx + R * 0.06, fy - R * 0.42), (fx + R * 0.14, fy - R * 0.12), (fx + R * 0.24, fy + T0)], (255, 132, 28), T0 * 0.7)
        K.poly([(fx - R * 0.08, fy + T0 * 0.6), (fx + R * 0.03, fy - R * 0.18), (fx + R * 0.12, fy + T0 * 0.6)], (255, 214, 90), 0)
    return K.done()

def vest(c):
    K = Canvas(int(R0 * 1.6))
    w, h = R0 * 0.62, R0 * 0.78      # ôm thân ~15x24px + viền
    top, bot = -h * 0.55, h * 0.45
    body = [(-w / 2, top + T0), (-w / 2 + T0 * 0.6, top), (w / 2 - T0 * 0.6, top), (w / 2, top + T0), (w / 2 + T0 * 0.3, bot - T0), (w / 2 - T0 * 0.5, bot), (-w / 2 + T0 * 0.5, bot), (-w / 2 - T0 * 0.3, bot - T0)]
    K.poly(body, c['metal'])
    K.line([(-w / 2 + T0 * 0.9, top + T0 * 1.8), (-w / 2 + T0 * 0.9, bot - T0 * 1.6)], c['shade'], T0 * 0.6)
    K.line([(-w / 2 + T0 * 0.6, bot - T0 * 1.4), (w / 2 - T0 * 0.4, bot - T0 * 1.4)], c['trim'], T0 * 0.9)
    if c.get('glow'): K.line([(w * 0.05, top + T0 * 1.5), (w * 0.18, top + h * 0.35), (w * 0.02, top + h * 0.55)], c['glow'], T0 * 0.5)
    # giáp vai phía trước
    K.circle(w * 0.2, top + T0 * 0.6, R0 * 0.2, c['metal'], T0 * 0.85)
    K.circle(w * 0.24, top + T0 * 0.2, R0 * 0.06, c['stud'])
    return K.done()

def cape(c, front=False):
    K = Canvas(int(R0 * 3.2))
    L = R0 * 1.25                 # dài tới gần đầu gối
    # neo tại cổ (0,0); bay về sau (trái) và xuống
    outer = [(T0 * 0.6, -T0 * 0.4), (-T0 * 1.2, -T0 * 0.6), (-R0 * 0.38, L * 0.35), (-R0 * 0.62, L * 0.78), (-R0 * 0.7, L * 1.0),
             (-R0 * 0.48, L * 0.9), (-R0 * 0.32, L * 1.02), (-R0 * 0.12, L * 0.88), (R0 * 0.02, L * 0.96), (R0 * 0.06, L * 0.6)]
    K.poly(outer, c['cloth'])
    K.line([(-T0 * 0.6, T0), (-R0 * 0.3, L * 0.55), (-R0 * 0.45, L * 0.88)], c['cloth2'], T0 * 0.7)
    K.line([(T0 * 0.2, T0 * 1.4), (-R0 * 0.08, L * 0.6), (-R0 * 0.14, L * 0.84)], c['cloth2'], T0 * 0.55)
    # cổ áo
    K.poly([(-T0 * 1.6, -T0 * 1.0), (T0 * 1.2, -T0 * 1.0), (T0 * 1.0, T0 * 0.8), (-T0 * 1.4, T0 * 0.8)], c['trim'], T0 * 0.7)
    return K.done()

def draw_all():
    out = {}
    for s, c in SETS.items():
        out[f'{s}_helm'] = helm(c); out[f'{s}_helmback'] = helm(c, back=True); out[f'{s}_vest'] = vest(c); out[f'{s}_cape'] = cape(c)
    return out
