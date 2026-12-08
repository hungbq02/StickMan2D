# Dò điểm neo trang bị trên frame thân player (EQ-02): tâm + bán kính đầu, trọng tâm + hướng thân, cổ.
# Đầu = vùng trắng lớn nhất (lấp lỗ mặt); thân = vùng trắng kế tiếp nằm dưới đầu, gần trục đầu.
import math, numpy as np
from PIL import Image
from scipy import ndimage

R0 = 43.8   # bán kính đầu chuẩn (px, frame 512) — trung vị đo trên mọi frame

def fit_head(white, lab, sizes, order):
    # Đầu có thể bị tay / cung / kiếm vắt ngang cắt làm nhiều mảnh => khớp vòng tròn bán kính ~R0 lên biên vùng trắng (RANSAC)
    big = np.isin(lab, [i + 1 for i in order[:6] if sizes[i] > 150])
    edge = big & ~ndimage.binary_erosion(big)
    ys, xs = np.nonzero(edge); pts = np.stack([xs, ys], 1).astype(float)
    if len(pts) < 20: return 0, 0, 0, False
    rng = np.random.default_rng(1); best = (0, None)
    for _ in range(600):
        p, q = pts[rng.integers(len(pts), size=2)]
        d = np.linalg.norm(q - p)
        if d < R0 * 0.6 or d >= 2 * R0: continue
        m = (p + q) / 2; hgt = np.sqrt(R0 * R0 - (d / 2) ** 2); nrm = np.array([-(q - p)[1], (q - p)[0]]) / d
        for c in (m + nrm * hgt, m - nrm * hgt):
            inl = np.abs(np.linalg.norm(pts - c, axis=1) - R0) < 1.8
            if inl.sum() > best[0]: best = (inl.sum(), c)
    if best[1] is None: return 0, 0, 0, False
    c = best[1]; inl = np.abs(np.linalg.norm(pts - c, axis=1) - R0) < 2.5
    # tinh chỉnh tâm + bán kính (Kasa) trên điểm trong
    P = pts[inl]; A = np.c_[2 * P, np.ones(len(P))]; bb = (P ** 2).sum(1)
    sol = np.linalg.lstsq(A, bb, rcond=None)[0]; cx, cy = sol[0], sol[1]; r = math.sqrt(sol[2] + cx * cx + cy * cy)
    ok = inl.sum() > 2 * math.pi * R0 * 0.45 and abs(r - R0) < 5
    return cx, cy, r, bool(ok)

def detect(path):
    im = Image.open(path).convert('RGBA'); a = np.array(im).astype(int)
    al = a[..., 3] > 128
    white = al & (a[..., :3].min(-1) > 190)
    lab, n = ndimage.label(white)
    if n == 0: return None
    sizes = ndimage.sum(white, lab, range(1, n + 1)); order = np.argsort(sizes)[::-1]
    cx, cy, r, round_ok = fit_head(white, lab, sizes, order)
    rx = ry = r
    if not round_ok:
        head = ndimage.binary_fill_holes(lab == order[0] + 1); ys, xs = np.nonzero(head)
        if head.sum() > 3000:
            cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
            rx, ry = (np.ptp(xs) + 1) / 2, (np.ptp(ys) + 1) / 2; r = math.sqrt(rx * ry); round_ok = True
    # viền đen: đo từ đỉnh vùng trắng lên
    t = 0; y = int(round(cy - r)) - 1; x = int(round(cx))
    while y > 0 and al[y, x] and not white[y, x]: t += 1; y -= 1
    res = dict(w=im.width, h=im.height, cx=cx, cy=cy, r=r, rx=rx, ry=ry, t=max(3, t), head_ok=bool(round_ok), torso=None)
    best = None
    for i in order[1:8]:
        if not (150 <= sizes[i] <= 700): continue          # thân ~260-440px; lưỡi kiếm ~1000px
        yy, xx = np.nonzero(lab == i + 1)
        mx, my = xx.mean(), yy.mean()
        cov = np.cov(np.vstack([xx - mx, yy - my])); ev, evec = np.linalg.eigh(cov)
        if math.sqrt(ev[1] / max(ev[0], 1e-3)) > 3.5: continue   # dài mảnh = kiếm / mũi tên
        d = math.hypot(mx - cx, my - cy) / r
        if not (1.05 <= d <= 1.95): continue
        if (np.hypot(xx - cx, yy - cy) < r + 6).mean() > 0.3: continue   # mảnh đầu bị tay cắt
        if best is None or abs(d - 1.42) < best[0]: best = (abs(d - 1.42), i, mx, my, ev, evec)
    if best:
        _, i, mx, my, ev, evec = best
        up = (cx - mx, cy - my); dn = math.hypot(*up); up = (up[0] / dn, up[1] / dn)
        # nghiêng: góc giữa hướng thân->đầu và trục đứng (ảnh y xuống) — dương = ngả về phía trước (phải)
        tilt = math.degrees(math.atan2(up[0], -up[1]))
        length = 2 * math.sqrt(ev[1]) * 1.7
        neck = (mx + up[0] * length / 2, my + up[1] * length / 2)
        res['torso'] = dict(x=mx, y=my, len=length, tilt=tilt, nx=neck[0], ny=neck[1], area=int(sizes[i]))
    return res
