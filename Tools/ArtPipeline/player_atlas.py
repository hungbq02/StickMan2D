# PF-01: đóng gói sprite player vào 1 Sprite Atlas V1 (giảm RAM texture + đổi texture giữa các draw call).
#   python -I -B -X utf8 Tools/ArtPipeline/player_atlas.py
# Mỗi frame player là 1 texture 512x512 riêng (ASTC 4x4 ~256KB) trong khi hình chỉ ~160-200px.
# 1) Mesh Type = Tight cho mọi sprite trong các thư mục nguồn (chỉ đổi dòng spriteMeshType của .meta):
#    Full Rect đóng gói cả canvas 512 => atlas không tiết kiệm gì.
# 2) Assets/_GamePlay/Art/Player/PlayerSprites.spriteatlas (+ .meta GUID cố định), packables = các thư mục nguồn.
# Thêm frame player mới vào các thư mục này => chạy lại (frame mới cần Tight; atlas tự gom theo thư mục).
# Frame player ở thư mục KHÁC => thêm thư mục vào FOLDERS rồi chạy lại.
import os, re, sys, uuid

ART = 'Assets/_GamePlay/Art/'
FOLDERS = [   # chỉ sprite player (Extras / hit effect của asset pack không dùng cho player)
    ART + 'Stick Figure Character Sprites 2D/Fighter sprites',
    ART + 'Stick Figure Character Sprites 2D/Sword sprites',
    ART + 'Player/Bow',
    ART + 'Player/Melee',
]
ATLAS = ART + 'Player/PlayerSprites.spriteatlas'
ATLAS_NAME = 'PlayerSprites'
ATLAS_FILE_ID = 4343727234628468602

# Sprite Atlas V1 (EditorSettings m_SpritePackerMode 4) — cùng mẫu Unity 2022.3 với atlas skin EQ-03
# (padding 4, tight, không xoay, không mipmap, 2048, vào build, Android ASTC 4x4 = format 48).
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
{packables}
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

def guid_of(path):
    return re.search(r'^guid: (\w+)', open(path + '.meta', encoding='utf-8').read(), re.M).group(1)

def tight_mesh(png):
    """Full Rect (0) => Tight (1); chỉ đổi đúng dòng đó. Trả True nếu có đổi."""
    meta = png + '.meta'
    m = open(meta, encoding='utf-8', newline='').read()
    t = re.sub(r'^(  spriteMeshType: )0(\r?)$', r'\g<1>1\2', m, flags=re.M)
    if t == m: return False
    open(meta, 'w', encoding='utf-8', newline='').write(t)
    return True

def packables_block():
    return '\n'.join('    - {fileID: 102900000, guid: %s, type: 3}' % guid_of(f) for f in FOLDERS)

def write_atlas():
    """Ghi atlas khi chưa có hoặc danh sách thư mục đổi. Unity tự điền m_PackedSprites... khi pack => không ghi đè khi đã đúng."""
    block = packables_block()
    if os.path.exists(ATLAS):
        cur = open(ATLAS, encoding='utf-8').read()
        m = re.search(r'^    packables:\n((?:    - .*\n)*)', cur, re.M)
        if m and m.group(1).rstrip('\n') == block: return False
    open(ATLAS, 'w', encoding='utf-8', newline='\n').write(
        ATLAS_TEMPLATE.replace('{name}', ATLAS_NAME).replace('{packables}', block))
    if not os.path.exists(ATLAS + '.meta'):
        guid = uuid.uuid5(uuid.NAMESPACE_URL, 'stickfigure/atlas/' + ATLAS_NAME).hex
        open(ATLAS + '.meta', 'w', encoding='utf-8', newline='\n').write(
            'fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: %d\n'
            '  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % (guid, ATLAS_FILE_ID))
    return True

def main():
    if not os.path.isdir('Assets'): sys.exit('chạy từ thư mục gốc project')
    total = changed = 0
    for folder in FOLDERS:
        assert os.path.isdir(folder) and os.path.exists(folder + '.meta'), folder
        for name in sorted(os.listdir(folder)):
            if not name.endswith('.png'): continue
            total += 1
            changed += tight_mesh(folder + '/' + name)
    wrote = write_atlas()
    print('sprite: %d, đổi sang Tight: %d; atlas %s: %s' % (total, changed, ATLAS, 'ghi mới' if wrote else 'giữ nguyên'))

if __name__ == '__main__':
    main()
