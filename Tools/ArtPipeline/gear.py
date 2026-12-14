# EQ-02: sinh trang bị mặc lên player.
#   python -I -B -X utf8 Tools/ArtPipeline/gear.py
# 1) vẽ sprite trang bị bằng code (gear_draw.py) => Assets/_GamePlay/Art/Equipment/Gear/*.png (+ .meta GUID cố định)
# 2) dò điểm neo mọi sprite thân player (gear_anchor.py) => Assets/Resources/Gear/GearLibrary.asset
# 3) skin (EQ-03): frame AI vẽ lại đã cài ở Art/Equipment/Skins/<set>/ (skin_install.py) => Resources/Gear/Skins/<set>.asset
#    (GearSkin from / to, chỉ nạp khi mặc bộ đó) + atlas riêng của bộ Skins/<set>/<set>.spriteatlas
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
TIER = {'iron': (1, 0), 'ember': (2, 1), 'void': (3, 2)}   # (bậc, SkinFxKind)
SKINS = ART + 'Equipment/Skins/'
OUT_SKINS = 'Assets/Resources/Gear/Skins/'
SKIN_SCRIPT_GUID = 'a0b8c98ae20a57cb81e6af42bb88ff6b'   # GearSkin.cs.meta
# Sprite Atlas V1 (EditorSettings m_SpritePackerMode 4) — mẫu lấy nguyên từ atlas Unity 2022.3 tạo bằng API
# (padding 4, tight, không xoay, không mipmap, 2048, vào build, Android ASTC 4x4 = format 48); packable = thư mục skin của bộ.
# Chỉ ghi khi chưa có: Unity tự điền danh sách sprite đã đóng gói (m_PackedSprites...) vào file khi pack.
ATLAS_TEMPLATE = '''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!687078895 &4343727234628468602
SpriteAtlas:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: {name}
  m_EditorData:
    serializedVersion: 2
    textureSettings:
      serializedVersion: 2
      anisoLevel: 0
      compressionQuality: 0
      maxTextureSize: 0
      textureCompression: 0
      filterMode: 1
      generateMipMaps: 0
      readable: 0
      crunchedCompression: 0
      sRGB: 1
    platformSettings:
    - serializedVersion: 3
      m_BuildTarget: DefaultTexturePlatform
      m_MaxTextureSize: 2048
      m_ResizeAlgorithm: 0
      m_TextureFormat: -1
      m_TextureCompression: 1
      m_CompressionQuality: 50
      m_CrunchedCompression: 0
      m_AllowsAlphaSplitting: 0
      m_Overridden: 0
      m_IgnorePlatformSupport: 0
      m_AndroidETC2FallbackOverride: 0
      m_ForceMaximumCompressionQuality_BC6H_BC7: 0
    - serializedVersion: 3
      m_BuildTarget: Android
      m_MaxTextureSize: 2048
      m_ResizeAlgorithm: 0
      m_TextureFormat: 48
      m_TextureCompression: 1
      m_CompressionQuality: 50
      m_CrunchedCompression: 0
      m_AllowsAlphaSplitting: 0
      m_Overridden: 1
      m_IgnorePlatformSupport: 0
      m_AndroidETC2FallbackOverride: 0
      m_ForceMaximumCompressionQuality_BC6H_BC7: 0
    packingSettings:
      serializedVersion: 2
      padding: 4
      blockOffset: 1
      allowAlphaSplitting: 0
      enableRotation: 0
      enableTightPacking: 1
      enableAlphaDilation: 0
    secondaryTextureSettings: {}
    variantMultiplier: 1
    packables:
    - {fileID: 102900000, guid: {folder}, type: 3}
    bindAsDefault: 1
    isAtlasV2: 0
    cachedData: {fileID: 0}
    packedSpriteRenderDataKeys: []
  m_MasterAtlas: {fileID: 0}
  m_PackedSprites: []
  m_PackedSpriteNamesToIndex: []
  m_RenderDataMap: {}
  m_Tag: {name}
  m_IsVariant: 0
'''

def stable_guid(key): return uuid.uuid5(uuid.NAMESPACE_URL, 'stickfigure/gear/' + key).hex

def body_sprites():
    fs = sorted(glob.glob(ART + 'Stick Figure Character Sprites 2D/*sprites/*.png'))
    fs += [f for f in sorted(glob.glob(ART + 'Player/Bow/bow_*.png')) if '_ovl_' not in f]
    return [f.replace('\\', '/') for f in fs]

def skin_sources():
    """mọi sprite đổi theo skin (EQ-03): thân + lớp phủ tay / vũ khí + mũi tên bay"""
    fs = body_sprites()
    fs += sorted(glob.glob(ART + 'Player/Melee/melee_ovl_*.png')) + sorted(glob.glob(ART + 'Player/Bow/bow_ovl_*.png'))
    fs += [ART + 'Player/Bow/arrow.png']
    return [f.replace(chr(92), '/') for f in fs]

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

def skin_pairs(set_id):
    """(guid sprite gốc, guid sprite skin) cho mọi sprite (thân / lớp phủ / mũi tên) có skin đã cài"""
    out = []
    for png in skin_sources():
        skin = SKINS + set_id + '/' + os.path.basename(png)
        if os.path.exists(skin) and os.path.exists(skin + '.meta'):
            tight_mesh(skin)
            out.append((read_meta(png)[0], read_meta(skin)[0]))
    return out

def tight_mesh(png):
    """skin: Mesh Type = Tight (meta copy từ frame gốc là Full Rect) — atlas đóng gói theo viền hình (~180px) thay vì cả canvas 512"""
    m = open(png + '.meta', encoding='utf-8').read()
    t = re.sub(r'^  spriteMeshType: 0$', '  spriteMeshType: 1', m, flags=re.M)
    if t != m: open(png + '.meta', 'w', encoding='utf-8', newline='\n').write(t)

def ref(guid): return '{fileID: 21300000, guid: %s, type: 3}' % guid

def write_native_meta(path, key, main_id=11400000):
    if not os.path.exists(path + '.meta'):
        open(path + '.meta', 'w', encoding='utf-8', newline='\n').write('fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: %d\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % (stable_guid(key), main_id))

def write_folder_meta(folder):
    if not os.path.exists(folder + '.meta'):
        open(folder + '.meta', 'w', encoding='utf-8', newline='\n').write('fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % stable_guid('folder/' + folder))

def write_skin(set_id, pairs):
    """Resources/Gear/Skins/<set>.asset (GearSkin) + atlas của bộ; bộ không còn skin => xoá asset cũ (không để tham chiếu treo)"""
    path = OUT_SKINS + set_id + '.asset'
    if not pairs:
        for f in (path, path + '.meta'):
            if os.path.exists(f): os.remove(f)
        return
    L = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:',
         '  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}',
         '  m_PrefabAsset: {fileID: 0}', '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
         '  m_Script: {fileID: 11500000, guid: %s, type: 3}' % SKIN_SCRIPT_GUID, '  m_Name: ' + set_id, '  m_EditorClassIdentifier: ']
    L += ['  from:'] + ['  - ' + ref(a) for a, _ in pairs]
    L += ['  to:'] + ['  - ' + ref(b) for _, b in pairs]
    os.makedirs(OUT_SKINS, exist_ok=True); write_folder_meta(OUT_SKINS.rstrip('/'))
    open(path, 'w', encoding='utf-8', newline='\n').write('\n'.join(L) + '\n')
    write_native_meta(path, 'skinasset/' + set_id)
    folder = SKINS + set_id
    write_folder_meta(folder)
    atlas = folder + '/' + set_id + '.spriteatlas'
    if not os.path.exists(atlas):
        fguid = re.search(r'^guid: (\w+)', open(folder + '.meta', encoding='utf-8').read(), re.M).group(1)
        open(atlas, 'w', encoding='utf-8', newline='\n').write(ATLAS_TEMPLATE.replace('{name}', set_id + 'Skin').replace('{folder}', fguid))
    write_native_meta(atlas, 'skinatlas/' + set_id, 4343727234628468602)

def remove_empty_skin_folder():
    if os.path.isdir(OUT_SKINS) and not os.listdir(OUT_SKINS):
        os.rmdir(OUT_SKINS)
        if os.path.exists(OUT_SKINS.rstrip('/') + '.meta'): os.remove(OUT_SKINS.rstrip('/') + '.meta')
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
    skins = {}
    for s, label in NAMES.items():
        L += ['  - id: ' + s, '    displayName: ' + label, '    helm: ' + ref(guids[s + '_helm']), '    helmBack: ' + ref(guids[s + '_helmback']),
              '    vest: ' + ref(guids[s + '_vest']), '    cape: ' + ref(guids[s + '_cape']),
              '    tier: %d' % TIER[s][0], '    fx: %d' % TIER[s][1]]
        pairs = skin_pairs(s)
        write_skin(s, pairs)
        skins[s] = len(pairs)
    remove_empty_skin_folder()
    L.append('  anchors:')
    print('skin: ' + ', '.join(f'{k} {v} frame' for k, v in skins.items()))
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
