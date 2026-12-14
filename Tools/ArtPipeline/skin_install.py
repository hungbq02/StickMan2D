# EQ-03: cài frame skin (AI vẽ lại, đã căn khớp bởi SpriteGenRuns/skins/gen_all.py + skin_fit.py) vào project.
#   python -I -B -X utf8 Tools/ArtPipeline/skin_install.py <thư mục run skins> [set ...]
# <run>/<set>/derived/<tên>.png (cung / mũi tên / lớp phủ dựng lại bằng rig — SpriteGenRuns/skins/derive.py), thiếu thì
# <run>/<set>/fit/<tên frame gốc>.png (AI vẽ lại, cùng canvas frame gốc) => Assets/_GamePlay/Art/Equipment/Skins/<set>/
# .meta = bản sao .meta của frame gốc (cùng pivot / PPU / import) với GUID cố định theo tên. Sau đó chạy gear.py.
import os, re, sys, json, shutil
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gear

OUT = gear.ART + 'Equipment/Skins/'

def folder_meta(folder):
    if not os.path.exists(folder + '.meta'):
        open(folder + '.meta', 'w', encoding='utf-8', newline='\n').write(
            'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n'
            '  assetBundleName: \n  assetBundleVariant: \n' % gear.stable_guid('folder/' + folder))

def main():
    run = sys.argv[1]; sets = sys.argv[2:] or list(gear.NAMES)
    by_name = {os.path.splitext(os.path.basename(p))[0]: p for p in gear.skin_sources()}
    os.makedirs(OUT, exist_ok=True); folder_meta(OUT.rstrip('/'))
    for s in sets:
        fit = os.path.join(run, s, 'fit'); der = os.path.join(run, s, 'derived'); rep = os.path.join(run, s, 'report.json')
        report = json.load(open(rep)) if os.path.exists(rep) else {}
        dst = OUT + s + '/'; os.makedirs(dst, exist_ok=True); folder_meta(dst.rstrip('/'))
        n, weak, missing = 0, [], []
        for name, src in sorted(by_name.items()):
            f = os.path.join(der, name + '.png')
            if not os.path.exists(f): f = os.path.join(fit, name + '.png')
            if not os.path.exists(f): missing.append(name); continue
            shutil.copyfile(f, dst + name + '.png')
            meta = open(src + '.meta', encoding='utf-8').read()
            meta = re.sub(r'^guid: \w+', 'guid: ' + gear.stable_guid('skin/%s/%s' % (s, name)), meta, flags=re.M)
            # ảnh nguồn của atlas bộ (gear.py ghi .spriteatlas, ASTC 4x4): không nén nguồn => atlas không nén chồng 2 lần;
            # Tight => atlas chỉ xếp phần có hình (Full Rect xếp nguyên khung 512, RAM ~7 lần)
            meta = re.sub(r'^(\s*)textureCompression: \d+', r'\g<1>textureCompression: 0', meta, flags=re.M)
            meta = re.sub(r'(buildTarget: Android\n(?:\s+\w+: .*\n)*?\s+overridden: )1', r'\g<1>0', meta)
            meta = re.sub(r'^(\s*)spriteMeshType: \d+', r'\g<1>spriteMeshType: 1', meta, flags=re.M)
            open(dst + name + '.png.meta', 'w', encoding='utf-8', newline='\n').write(meta)
            n += 1
            if f.startswith(fit) and not report.get(name, {}).get('ok'): weak.append(name)
        print(f'{s}: cài {n}/{len(by_name)} frame' + (f' · THIẾU {len(missing)}: {missing[:8]}' if missing else '')
              + (f' · dưới ngưỡng khớp {len(weak)}: {weak[:8]}' if weak else ''))

if __name__ == '__main__':
    main()
