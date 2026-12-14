"""Ảnh chân dung bộ trang bị cho màn hình trang bị (EQ-06).

Cắt sát frame skin đứng yên cầm kiếm (sword_Idle_0001) của mỗi bộ -> ô vuông 320px, nền trong suốt,
ghi Assets/Resources/Gear/Portraits/<set>.png (UI nạp bằng Resources, KHÔNG nạp GearSkin cả bộ).
Chạy lại khi gen lại skin: python -I -B -X utf8 Tools/ArtPipeline/gear_portraits.py
"""
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SKINS = ROOT / 'Assets/_GamePlay/Art/Equipment/Skins'
OUT = ROOT / 'Assets/Resources/Gear/Portraits'
SETS = ('iron', 'ember', 'void')
FRAME = 'sword_Idle_0001.png'
SIZE = 320
PAD = 0.06  # lề quanh nhân vật (tỉ lệ cạnh ô)


def portrait(src: Path) -> Image.Image:
    im = Image.open(src).convert('RGBA')
    box = im.getchannel('A').point(lambda a: 255 if a > 8 else 0).getbbox()
    if box is None:
        raise SystemExit(f'{src}: frame rỗng')
    im = im.crop(box)
    inner = int(SIZE * (1 - 2 * PAD))
    k = inner / max(im.width, im.height)
    im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    out = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    out.paste(im, ((SIZE - im.width) // 2, SIZE - int(SIZE * PAD) - im.height), im)  # đứng sát đáy ô
    return out


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    for s in SETS:
        src = SKINS / s / FRAME
        if not src.exists():
            print(f'thiếu {src}', file=sys.stderr)
            return 1
        portrait(src).save(OUT / f'{s}.png')
        print(f'{s}: {OUT / (s + ".png")}')
    return 0


if __name__ == '__main__':
    sys.exit(main())
