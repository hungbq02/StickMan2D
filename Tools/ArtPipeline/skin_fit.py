"""Căn frame AI vẽ lại (skin) về đúng cỡ / vị trí frame thân gốc.

register(orig, gen, k0): thử tỉ lệ quanh k0, mỗi tỉ lệ tìm dịch chuyển tốt nhất bằng
tương quan FFT giữa nét mực (pixel tối) của hai ảnh, trả về ảnh 512x512 đã đặt đúng chỗ + điểm.
"""
import numpy as np
from PIL import Image, ImageFilter

INK = 90  # độ sáng < INK và alpha > 128 = nét viền


def ink_mask(rgba):
    a = np.asarray(rgba, np.float32)
    lum = a[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)
    return ((lum < INK) & (a[..., 3] > 128)).astype(np.float32)


def blur(m, r):
    im = Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
    return np.asarray(im, np.float32) / 255.0


def _xcorr(a, b):
    """tương quan vòng của a (mẫu) trên b; trả về (dy, dx, giá trị) cực đại."""
    H, W = b.shape
    A = np.zeros((H, W), np.float32); A[:a.shape[0], :a.shape[1]] = a
    c = np.fft.irfft2(np.fft.rfft2(b) * np.conj(np.fft.rfft2(A)), s=(H, W))
    i = int(np.argmax(c)); dy, dx = divmod(i, W)
    if dy > H // 2: dy -= H
    if dx > W // 2: dx -= W
    return dy, dx, float(c.flat[i])


def place(gen, s, dx, dy, size):
    g = gen.resize((max(1, round(gen.width * s)), max(1, round(gen.height * s))), Image.LANCZOS)
    c = Image.new('RGBA', size, (0, 0, 0, 0))
    c.paste(g, (dx, dy), g)
    return c


def register(orig, gen, k0, span=0.10, step=0.01):
    orig = orig.convert('RGBA'); gen = gen.convert('RGBA')
    W, H = orig.size
    om = blur(ink_mask(orig), 2.0)
    pad = 256
    big = np.zeros((H + 2 * pad, W + 2 * pad), np.float32); big[pad:pad + H, pad:pad + W] = om
    gm0 = ink_mask(gen)
    best = None
    for s in np.arange(k0 * (1 - span), k0 * (1 + span) + 1e-9, step * k0):
        g = Image.fromarray((gm0 * 255).astype(np.uint8)).resize(
            (round(gen.width * s), round(gen.height * s)), Image.BILINEAR)
        gm = blur(np.asarray(g, np.float32) / 255.0, 2.0)
        if gm.shape[0] > big.shape[0] or gm.shape[1] > big.shape[1]: continue
        dy, dx, v = _xcorr(gm, big)
        score = v / (np.sqrt((gm ** 2).sum() * (om ** 2).sum()) + 1e-9)
        if best is None or score > best[0]:
            best = (score, s, dx - pad, dy - pad)
    score, s, dx, dy = best
    return place(gen, s, dx, dy, (W, H)), dict(score=round(score, 4), scale=round(float(s), 4), dx=int(dx), dy=int(dy))


def coverage(orig, placed):
    """tỉ lệ nét gốc (giãn 3px) được nét mới phủ — đo độ khớp tư thế."""
    om = ink_mask(orig); pm = blur(ink_mask(placed), 3.0) > 0.05
    return float((om * pm).sum() / (om.sum() + 1e-9))
