# EQ-02: sinh trang bị mặc lên player.
#   python -I -B -X utf8 Tools/ArtPipeline/gear.py
# 1) vẽ sprite trang bị bằng code (gear_draw.py) => Assets/_GamePlay/Art/Equipment/Gear/*.png (+ .meta GUID cố định)
# 2) dò điểm neo mọi sprite thân player (gear_anchor.py) => Assets/Resources/Gear/GearLibrary.asset
# Không sửa tay asset sinh ra. Thêm frame thân mới / đổi art => chạy lại.
import os, re, sys, glob, math, uuid
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from PIL import Image
import gear_anchor as GA, gear_draw as GD

ART = 'Assets/_GamePlay/Art/'
OUT_ART = ART + 'Equipment/Gear/'
OUT_LIB = 'Assets/Resources/Gear/GearLibrary.asset'
SCRIPT_GUID = '4f92a26494f055788fb7c6489756fd24'   # GearLibrary.cs.meta
META_TEMPLATE = ART + 'Stick Figure Character Sprites 2D/Sword sprites/sword_Idle_0001.png.meta'
NAMES = {'iron': 'IRON', 'ember': 'EMBER', 'void': 'VOID'}

def stable_guid(key): return uuid.uuid5(uuid.NAMESPACE_URL, 'stickfigure/gear/' + key).hex

def body_sprites():
    fs = sorted(glob.glob(ART + 'Stick Figure Character Sprites 2D/*sprites/*.png'))
    fs += [f for f in sorted(glob.glob(ART + 'Player/Bow/bow_*.png')) if '_ovl_' not in f]
    return [f.replace('\\', '/') for f in fs]

def read_meta(png):
    m = open(png + '.meta', encoding='utf-8').read()
    guid = re.search(r'^guid: (\w+)', m, re.M).group(1)
    ppu = float(re.search(r'spritePixelsToUnits: ([\d.]+)', m).group(1))
    pv = re.search(r'spritePivot: \{x: ([\d.]+), y: ([\d.]+)\}', m); px, py = float(pv.group(1)), float(pv.group(2))
    assert re.search(r'spriteMode: 1', m), png + ': cần Sprite Mode = Single'
    return guid, ppu, px, py

def write_sprite(name, im):
    os.makedirs(OUT_ART, exist_ok=True)
    path = OUT_ART + name + '.png'; im.save(path, optimize=True)
    if not os.path.exists(path + '.meta'):
        t = open(META_TEMPLATE, encoding='utf-8').read()
        t = re.sub(r'^guid: \w+', 'guid: ' + stable_guid('sprite/' + name), t, flags=re.M)
        open(path + '.meta', 'w', encoding='utf-8', newline='\n').write(t)
    return re.search(r'^guid: (\w+)', open(path + '.meta', encoding='utf-8').read(), re.M).group(1)

def ref(guid): return '{fileID: 21300000, guid: %s, type: 3}' % guid
def v2(x, y): return '{x: %s, y: %s}' % (f'{x:.4f}'.rstrip('0').rstrip('.') or '0', f'{y:.4f}'.rstrip('0').rstrip('.') or '0')

def anchor_entry(png, d):
    guid, ppu, px, py = read_meta(png)
    W, H = d['w'], d['h']
    U = lambda x, y: ((x - px * W) / ppu, ((H - y) - py * H) / ppu)   # pixel ảnh (y xuống) -> local đơn vị so với pivot
    r = d['r']; T = d['torso']
    if T is None:   # thân bị tay / kiếm che: mặc định ngay dưới đầu, thẳng đứng
        T = dict(x=d['cx'], y=d['cy'] + r * 1.42, tilt=0.0, nx=d['cx'], ny=d['cy'] + r * 1.05)
    tilt = max(-95.0, min(95.0, T['tilt']))
    back = '_climb_' in os.path.basename(png)
    return dict(sprite=guid, head=U(d['cx'], d['cy']), hs=(d['rx'] / GA.R0, d['ry'] / GA.R0),
                torso=U(T['x'], T['y']), neck=U(T['nx'], T['ny']), tilt=-tilt, back=back)

def main():
    sprites = GD.draw_all()
    guids = {n: write_sprite(n, im) for n, im in sprites.items()}
    entries, failed = [], []
    for png in body_sprites():
        d = GA.detect(png)
        if not d or not d['head_ok']: failed.append(os.path.basename(png)); continue
        entries.append(anchor_entry(png, d))
    L = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:',
         '  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}',
         '  m_PrefabAsset: {fileID: 0}', '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
         '  m_Script: {fileID: 11500000, guid: %s, type: 3}' % SCRIPT_GUID, '  m_Name: GearLibrary', '  m_EditorClassIdentifier: ',
         '  helmTiltFactor: 0.6', '  sets:']
    for s, label in NAMES.items():
        L += ['  - id: ' + s, '    displayName: ' + label, '    helm: ' + ref(guids[s + '_helm']), '    helmBack: ' + ref(guids[s + '_helmback']),
              '    vest: ' + ref(guids[s + '_vest']), '    cape: ' + ref(guids[s + '_cape'])]
    L.append('  anchors:')
    for e in entries:
        L += ['  - sprite: ' + ref(e['sprite']), '    head: ' + v2(*e['head']), '    headScale: ' + v2(*e['hs']),
              '    torso: ' + v2(*e['torso']), '    neck: ' + v2(*e['neck']), '    tilt: %.2f' % e['tilt'], '    back: %d' % e['back']]
    os.makedirs(os.path.dirname(OUT_LIB), exist_ok=True)
    open(OUT_LIB, 'w', encoding='utf-8', newline='\n').write('\n'.join(L) + '\n')
    for path, key in ((OUT_LIB + '.meta', 'asset/GearLibrary'),):
        if not os.path.exists(path):
            open(path, 'w', encoding='utf-8', newline='\n').write('fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % stable_guid(key))
    for folder in (OUT_ART.rstrip('/'), os.path.dirname(OUT_LIB)):
        if not os.path.exists(folder + '.meta'):
            open(folder + '.meta', 'w', encoding='utf-8', newline='\n').write('fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % stable_guid('folder/' + folder))
    total = len(entries) + len(failed)
    print(f'sprite trang bị: {len(sprites)} · neo: {len(entries)}/{total} frame thân' + (f' · KHÔNG neo được: {failed}' if failed else ''))
    return 0 if not failed else 1

if __name__ == '__main__':
    sys.exit(main())
