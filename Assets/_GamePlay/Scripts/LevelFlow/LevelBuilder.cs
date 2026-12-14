using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Dựng một màn từ LevelLayout trên nền scene sao chép từ SampleScene (Level1 / Level2):
// tắt nội dung cũ (Map, LevelContent, enemy đặt sẵn, boss không dùng) -> dựng terrain (collider + hình tile)
// -> sinh placement từ LevelRegistrySO -> đấu trường boss -> dời player / camera / nền -> cổng ra -> vùng chết dưới hố.
// Boss theo bậc màn (bossTier, LV-07); màn có rewardGear: boss chết lần đầu => trao bộ (EQ-05: Void ở Level4).
// Bục "platform" = bệ một chiều (PlatformEffector2D). Đấu trường dựng bằng code ở layout.arenaMinX..arenaMaxX:
// BossEncounter của scene (DemonArena / UnmakerArena) + boss được dời vào đó, tường đỏ của scene bỏ, thay bằng 2 cột đá
// (ArenaPillars: trồi lên khi Started, hạ khi Ended).
public class LevelBuilder : MonoBehaviour
{
    private static readonly string[] SceneRootsToDisable = { "Map", "LevelContent" };

    private const int GroundLayer = 8;
    private const int LadderLayer = 9;
    private const int WallLayer = 10;
    private const float GroundStripHeight = 1.2f; // dải ground_tile như Map/Ground trong SampleScene
    private const float GroundStripLift = 0.12f;  // mép hình cao hơn mặt collider (viền cỏ)
    private const float ExitHeight = 3.4f;
    private const float PlatformSurfaceArc = 160f; // bệ một chiều: chỉ va chạm từ phía trên (±80°)
    private const int PillarSortingOrder = -7;     // sau lớp đất (-6 / -5) => phần cột còn dưới sàn bị đất che

    private LevelLayout layout;
    private LevelRegistrySO registry;
    private LevelRegistrySO.Theme theme;
    private Transform terrainRoot, contentRoot;
    private PlayerController player;
    private readonly List<EnemyController> enemies = new List<EnemyController>();

    public LevelLayout Layout => layout;
    public BossEncounter Encounter { get; private set; }
    public LevelExit Exit { get; private set; }
    public ArenaPillars Pillars { get; private set; }

    public void Build(LevelLayout levelLayout, LevelRegistrySO levelRegistry)
    {
        layout = levelLayout;
        registry = levelRegistry;
        theme = registry.FindTheme(layout.theme);
        foreach (string error in layout.Validate(registry.Has))
            Debug.LogWarning("[LevelBuilder] " + error);

        terrainRoot = new GameObject("Terrain").transform;
        terrainRoot.SetParent(transform, false);
        contentRoot = new GameObject("Content").transform;
        contentRoot.SetParent(transform, false);

        DisableSceneContent();
        BuildTerrain();
        SpawnPlacements();
        BuildArena();
        if (Encounter != null && Encounter.Boss != null && layout.bossTier > 1)
            Encounter.Boss.SetTier(layout.BossHealthMultiplier, layout.BossDamageMultiplier); // LV-07: boss mạnh theo bậc màn
        PlacePlayer();
        SetupCamera();
        SetupBackground();

        var message = LevelMessageUI.Create(transform);
        BuildExit(message);
        message.Show(layout.title, layout.subtitle, 3f);
        HookFinalReward(message);
    }

    // EQ-05: hạ boss màn có rewardGear (Level4: Void) lần đầu => trao bộ ngay lúc boss chết (không chờ BossEncounter.Ended — bắn cả khi
    // player chết, trễ vì chờ xác tan; thoát màn lúc đó sẽ mất thưởng). Boss reset khi player chết không gọi OnDeath.
    private void HookFinalReward(LevelMessageUI message)
    {
        if (string.IsNullOrEmpty(layout.rewardGear) || Encounter == null || Encounter.Boss == null) return;
        Health bossHealth = Encounter.Boss.GetComponent<Health>();
        if (bossHealth == null) return;
        bossHealth.OnDeath += () =>
        {
            string id = layout.rewardGear;
            if (!GearInventory.Grant(id) || message == null) return;
            GearSet set = GearLibrary.Load() != null ? GearLibrary.Load().Find(id) : null;
            message.Show($"{(set != null ? set.displayName : id.ToUpperInvariant())} SET OBTAINED", "Equip it at a shrine", 3f);
        };
    }


    // ---------- nội dung cũ của scene ----------

    // Boss không có sẵn trong scene (boss mới chỉ dùng ở 1 màn, vd AshKing ở Level8) => dựng prefab "<boss>Arena" của
    // LevelRegistry (BossEncounter + boss con) để không phải sửa SampleScene rồi copy lại mọi Level*.unity.
    public const string BossArenaSuffix = "Arena";

    private void SpawnBossArenaIfMissing()
    {
        if (string.IsNullOrEmpty(layout.boss)) return;
        foreach (var encounter in FindObjectsOfType<BossEncounter>())
            if (encounter.Boss != null && encounter.Boss.name.Contains(layout.boss)) return;
        var entry = registry.Find(layout.boss + BossArenaSuffix);
        if (entry == null || entry.prefab == null) return;
        var go = Instantiate(entry.prefab);
        go.name = entry.prefab.name;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
    }

    private void DisableSceneContent()
    {
        SpawnBossArenaIfMissing();
        foreach (var root in gameObject.scene.GetRootGameObjects())
            if (System.Array.IndexOf(SceneRootsToDisable, root.name) >= 0)
                root.SetActive(false);

        foreach (var encounter in FindObjectsOfType<BossEncounter>())
        {
            bool keep = Encounter == null && encounter.Boss != null && !string.IsNullOrEmpty(layout.boss)
                        && encounter.Boss.name.Contains(layout.boss);
            if (keep)
            {
                Encounter = encounter; // BuildArena dời vào đấu trường của layout
                continue;
            }
            if (encounter.Boss != null) encounter.Boss.gameObject.SetActive(false);
            encounter.gameObject.SetActive(false);
        }
        if (Encounter == null) Debug.LogWarning($"[LevelBuilder] không thấy BossEncounter của boss '{layout.boss}' — cổng ra mở sẵn");

        // enemy đặt sẵn trong scene (ngoài boss của màn)
        foreach (var enemy in FindObjectsOfType<EnemyController>())
            if (Encounter == null || enemy != Encounter.Boss)
                enemy.gameObject.SetActive(false);
    }

    // ---------- terrain ----------

    private void BuildTerrain()
    {
        foreach (var piece in layout.terrain) BuildPiece(piece);

        // tường biên hai đầu level
        float bottom = layout.deathY - 30f, top = layout.maxY + 5f;
        BuildPiece(new TerrainPiece { type = TerrainPiece.Wall, x0 = layout.minX - 4f, x1 = layout.minX, bottom = bottom, top = top });
        BuildPiece(new TerrainPiece { type = TerrainPiece.Wall, x0 = layout.maxX, x1 = layout.maxX + 4f, bottom = bottom, top = top });

        // hố: phủ màu tối từ mép nền xuống (che dải nền Underground của scene)
        var floor = layout.FloorPieces();
        foreach (var pit in layout.Pits())
        {
            float edgeTop = LevelLayout.ArenaFloorY;
            foreach (var g in floor)
                if (Mathf.Abs(g.x1 - pit.x) < 0.01f || Mathf.Abs(g.x0 - pit.y) < 0.01f) edgeTop = Mathf.Min(edgeTop, g.top);
            var go = new GameObject($"Pit {pit.x:0.#}..{pit.y:0.#}");
            go.transform.SetParent(terrainRoot, false);
            AddSolidSprite(go.transform, pit.x, pit.y, layout.deathY - 30f, edgeTop - 0.05f, registry.pit, -6);
            AddPitEdges(go.transform, floor, pit.x, pit.y);
        }
        AddDecorations();
    }

    // ---------- polish (VP-01) ----------

    private const float SlabLift = 0.04f;      // mặt phiến đá nhô hơn mặt va chạm chút (viền sáng nằm đúng chỗ đứng)
    private const float PitEdgeInset = 0.45f;  // vách mép hố: phần gờ ăn vào trong đất

    // Bệ một chiều: phiến đá tile ngang (viền 2 đầu giữ nguyên), mặt trên = mặt đứng
    private void AddSlab(Transform parent, float x0, float x1, float top)
    {
        Sprite sprite = registry.platformSlab;
        var sr = NewRenderer(parent, "Slab", sprite, -5, theme != null ? theme.groundTint : Color.white);
        sr.drawMode = SpriteDrawMode.Tiled;
        float h = sprite.bounds.size.y;
        sr.size = new Vector2(Mathf.Max(x1 - x0, sprite.border.x / sprite.pixelsPerUnit * 2f), h);
        // pivot giữa => tâm hình ở giữa bệ, mép trên = top + SlabLift (ảnh có viền sáng ở ~3/56 từ trên)
        sr.transform.position = new Vector3((x0 + x1) * 0.5f, top + SlabLift - h * 0.5f + h * 3f / 56f, 0f);
    }

    // Vách đá lởm chởm ở 2 mép hố (che mép phẳng của dải đất), mỗi bên theo độ cao nền của chính nó
    private void AddPitEdges(Transform parent, List<TerrainPiece> floor, float pitX0, float pitX1)
    {
        if (registry.pitEdge == null) return;
        foreach (var g in floor)
        {
            if (Mathf.Abs(g.x1 - pitX0) < 0.01f) AddPitEdge(parent, pitX0 - PitEdgeInset, g.top, false);
            if (Mathf.Abs(g.x0 - pitX1) < 0.01f) AddPitEdge(parent, pitX1 + PitEdgeInset, g.top, true);
        }
    }

    private void AddPitEdge(Transform parent, float x, float top, bool flip)
    {
        var sr = NewRenderer(parent, flip ? "EdgeR" : "EdgeL", registry.pitEdge, -4, theme != null ? theme.groundTint : Color.white);
        sr.flipX = flip; // pivot trên-trái: lật => hình mọc sang trái của điểm đặt
        sr.transform.position = new Vector3(x, top + GroundStripLift - 0.04f, 0f);
    }

    // Đồ trang trí nền trên mặt đất (sau quái / player, trước nền xa), tất định theo tên scene
    private void AddDecorations()
    {
        if (registry.decorations == null || registry.decorations.Length == 0) return;
        var avoid = new List<float>();
        foreach (var p in layout.placements) avoid.Add(p.x);
        int seed = gameObject.scene.name.GetHashCode();
        var root = new GameObject("Decorations");
        root.transform.SetParent(terrainRoot, false);
        foreach (var spot in LevelDecor.Scatter(layout.terrain, avoid, layout.arenaMinX, layout.arenaMaxX, registry.decorations.Length, seed))
        {
            Sprite sprite = registry.decorations[spot.sprite];
            if (sprite == null) continue;
            var sr = NewRenderer(root.transform, sprite.name, sprite, -8, theme != null ? theme.groundTint : Color.white);
            sr.flipX = spot.flip;
            sr.transform.position = new Vector3(spot.x, spot.y + GroundStripLift - 0.06f, 0f);
        }
    }

    private void BuildPiece(TerrainPiece t)
    {
        var go = new GameObject($"{t.type} {t.x0:0.#}..{t.x1:0.#}");
        go.transform.SetParent(terrainRoot, false);
        go.transform.position = new Vector3((t.x0 + t.x1) * 0.5f, (t.top + t.bottom) * 0.5f, 0f);
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(t.Width, t.top - t.bottom);

        switch (t.type)
        {
            case TerrainPiece.Ladder:
                go.layer = LadderLayer;
                box.isTrigger = true;
                AddTiled(go.transform, registry.ladder, t.x0 - 0.1f, t.x1 + 0.1f, t.bottom, t.top, -7, Color.white);
                break;
            case TerrainPiece.Wall:
                go.layer = WallLayer;
                AddTiled(go.transform, registry.wall, t.x0, t.x1, t.bottom, t.top, -6, Color.white);
                break;
            default: // ground / block / platform
                go.layer = GroundLayer;
                float height = t.top - t.bottom;
                if (t.type == TerrainPiece.Platform && registry.platformSlab != null)
                {
                    AddSlab(go.transform, t.x0, t.x1, t.top);
                    MakeOneWay(go, box);
                    break;
                }
                float strip = t.type == TerrainPiece.Platform ? Mathf.Min(0.7f, height + 0.3f) : Mathf.Min(GroundStripHeight, height + GroundStripLift);
                Color fill = theme != null ? theme.fill : registry.fill;
                if (height > strip - GroundStripLift)
                    AddSolidSprite(go.transform, t.x0, t.x1, t.bottom, t.top - strip * 0.5f, fill, -6);
                AddStrip(go.transform, t.x0, t.x1, t.top + GroundStripLift, strip);
                if (t.type == TerrainPiece.Platform) MakeOneWay(go, box);
                break;
        }
    }

    // Bệ một chiều: nhảy xuyên từ dưới lên / đi xuyên cạnh bên, đứng được trên mặt. GroundCheck bỏ qua bệ khi đang bay lên
    // và không coi cạnh bệ là tường.
    private static void MakeOneWay(GameObject go, BoxCollider2D box)
    {
        box.usedByEffector = true;
        var effector = go.AddComponent<PlatformEffector2D>();
        effector.useColliderMask = false;
        effector.useOneWay = true;
        effector.surfaceArc = PlatformSurfaceArc;
        effector.useSideFriction = false;
        effector.useSideBounce = false;
    }

    // ---------- đấu trường boss ----------

    // Dời trigger + boss vào đấu trường của layout, đặt biên cho đòn Teleport, dựng 2 cột đá chìm dưới sàn.
    private void BuildArena()
    {
        if (Encounter == null) return;
        Vector3 trigger = Encounter.transform.position;
        Vector3 boss = Encounter.Boss.transform.position; // sàn đấu trường scene = ArenaFloorY => giữ nguyên y
        Encounter.Relocate(new Vector3(layout.ArenaTriggerX, trigger.y, trigger.z), new Vector3(layout.ArenaBossX, boss.y, boss.z));
        Encounter.UseArena(layout.arenaMinX, layout.arenaMaxX);

        var root = new GameObject("BossArena");
        root.transform.SetParent(contentRoot, false);
        float bottom = LevelLayout.ArenaFloorY - 0.5f;
        float top = layout.maxY + 2f; // cao quá biên camera => không nhảy / bị hất qua được
        var pillars = new[]
        {
            BuildPillar(root.transform, "Pillar L", layout.arenaMinX - LevelLayout.ArenaPillarWidth, layout.arenaMinX, bottom, top),
            BuildPillar(root.transform, "Pillar R", layout.arenaMaxX, layout.arenaMaxX + LevelLayout.ArenaPillarWidth, bottom, top),
        };
        Pillars = root.AddComponent<ArenaPillars>();
        Pillars.Init(Encounter, pillars, top - bottom + 0.3f);
        Pillars.SetDust(registry.pillarDust, LevelLayout.ArenaFloorY);
    }

    private Rigidbody2D BuildPillar(Transform parent, string objName, float x0, float x1, float bottom, float top)
    {
        var go = new GameObject(objName) { layer = WallLayer };
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3((x0 + x1) * 0.5f, (bottom + top) * 0.5f, 0f);
        var body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(x1 - x0, top - bottom);
        AddTiled(go.transform, registry.wall, x0, x1, bottom, top, PillarSortingOrder, Color.white);
        return body;
    }

    // Dải mặt đất: ground_tile tile ngang, co theo chiều cao dải (giữ tỉ lệ ô)
    private void AddStrip(Transform parent, float x0, float x1, float topY, float height)
    {
        var sprite = registry.ground;
        if (sprite == null) return;
        var sr = NewRenderer(parent, "Strip", sprite, -5, theme != null ? theme.groundTint : Color.white);
        float k = height / sprite.bounds.size.y;
        sr.transform.localScale = new Vector3(k, k, 1f);
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2((x1 - x0) / k, sprite.bounds.size.y);
        sr.transform.position = new Vector3((x0 + x1) * 0.5f, topY - height * 0.5f, 0f);
    }

    private void AddTiled(Transform parent, Sprite sprite, float x0, float x1, float y0, float y1, int order, Color color)
    {
        if (sprite == null) return;
        var sr = NewRenderer(parent, "Visual", sprite, order, color);
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(x1 - x0, y1 - y0);
        sr.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
    }

    private void AddSolidSprite(Transform parent, float x0, float x1, float y0, float y1, Color color, int order)
    {
        var sprite = registry.solid;
        if (sprite == null || y1 <= y0) return;
        var sr = NewRenderer(parent, "Fill", sprite, order, color);
        Vector2 size = sprite.bounds.size;
        sr.transform.localScale = new Vector3((x1 - x0) / size.x, (y1 - y0) / size.y, 1f);
        sr.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
    }

    private static SpriteRenderer NewRenderer(Transform parent, string objName, Sprite sprite, int order, Color color)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.color = color;
        return sr;
    }

    // ---------- placement ----------

    private void SpawnPlacements()
    {
        // sinh dưới object tắt => cấu hình field (phase, elite, link cổng, vị trí) xong rồi mới Awake / OnEnable
        var staging = new GameObject("Staging");
        staging.SetActive(false);
        staging.transform.SetParent(transform, false);

        var byId = new Dictionary<string, GameObject>();
        var spawned = new List<KeyValuePair<Placement, GameObject>>();
        foreach (var p in layout.placements)
        {
            var entry = registry.Find(p.key);
            if (entry == null || entry.prefab == null)
            {
                Debug.LogWarning($"[LevelBuilder] không có prefab cho key '{p.key}'");
                continue;
            }
            var pos = new Vector3(p.x, p.y + p.h + entry.yOffset, 0f);
            var go = Instantiate(entry.prefab, pos, Quaternion.identity, staging.transform);
            go.name = string.IsNullOrEmpty(p.id) ? $"{p.key} x{p.x:0.#}" : $"{p.key} {p.id}";
            Configure(go, p);
            if (!string.IsNullOrEmpty(p.id)) byId[p.id] = go;
            spawned.Add(new KeyValuePair<Placement, GameObject>(p, go));
        }

        foreach (var pair in spawned)
        {
            if (pair.Key.links == null || pair.Key.links.Length == 0) continue;
            var target = pair.Value.GetComponent<BowTarget>();
            if (target == null) continue;
            var gates = new List<Gate>();
            foreach (string link in pair.Key.links)
                if (byId.TryGetValue(link, out var gateGo) && gateGo.TryGetComponent(out Gate gate)) gates.Add(gate);
                else Debug.LogWarning($"[LevelBuilder] BowTarget {pair.Value.name}: không thấy Gate '{link}'");
            SetField(target, "gates", gates.ToArray());
        }

        foreach (var pair in spawned) pair.Value.transform.SetParent(contentRoot, true);
        Destroy(staging);
    }

    private void Configure(GameObject go, Placement p)
    {
        if (p.facing < 0)
        {
            var s = go.transform.localScale;
            go.transform.localScale = new Vector3(-Mathf.Abs(s.x), s.y, s.z);
        }
        if (go.TryGetComponent(out Pendulum pendulum))
        {
            SetField(pendulum, "phaseOffset", p.phase);
            if (p.length > 0f) SetField(pendulum, "length", p.length);
        }
        if (go.TryGetComponent(out SpikeTrap spikes)) SetField(spikes, "phaseOffset", p.phase);
        if (go.TryGetComponent(out EnemyController enemy))
        {
            if (p.eliteChance >= 0f) SetField(enemy, "eliteChance", p.eliteChance);
            if (p.forceElite) SetField(enemy, "forceElite", true);
            enemies.Add(enemy);
        }
        if (go.TryGetComponent(out Breakable breakable) && p.dropChance >= 0f) SetField(breakable, "dropChance", p.dropChance);
    }

    // Field [SerializeField] private của component có sẵn (không sửa script gốc)
    private static void SetField(Component target, string field, object value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            var info = type.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (info == null) continue;
            info.SetValue(target, value);
            return;
        }
        Debug.LogWarning($"[LevelBuilder] {target.GetType().Name} không có field '{field}'");
    }

    // ---------- player / camera / nền ----------

    private void PlacePlayer()
    {
        player = FindObjectOfType<PlayerController>();
        if (player == null) { Debug.LogWarning("[LevelBuilder] không thấy PlayerController"); return; }
        var spawn = new Vector2(layout.startX, layout.startY + LevelLayout.PlayerPivotHeight);
        player.transform.position = spawn;
        if (player.Rigidbody != null)
        {
            player.Rigidbody.position = spawn;
            player.Rigidbody.velocity = Vector2.zero;
        }
        player.SetSpawnPoint(spawn);
    }

    private void SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var follow = cam.GetComponent<CameraFollow>();
        if (follow == null) return;
        SetField(follow, "bounds", new Rect(layout.minX, layout.minY, layout.maxX - layout.minX, layout.maxY - layout.minY));
        follow.SnapToTarget();
    }

    private void SetupBackground()
    {
        float width = layout.maxX - layout.minX;
        float center = (layout.minX + layout.maxX) * 0.5f;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (root.name == "Underground")
            {
                var s = root.transform.localScale;
                root.transform.localScale = new Vector3(width + 80f, s.y, s.z);
                root.transform.position = new Vector3(center, root.transform.position.y, root.transform.position.z);
            }
            else if (root.name == "UndergroundFade" && root.TryGetComponent(out SpriteRenderer fade))
            {
                fade.size = new Vector2(width + 80f, fade.size.y);
                root.transform.position = new Vector3(center, root.transform.position.y, root.transform.position.z);
            }
        }

        // ParallaxLayer chụp vị trí lúc Start (chạy sau hàm này): đưa lớp nền về chỗ camera mới, nới rộng để không lộ mép
        var cam = Camera.main;
        foreach (var layer in FindObjectsOfType<ParallaxLayer>())
        {
            var field = typeof(ParallaxLayer).GetField("centerOnCameraAtStart", BindingFlags.Instance | BindingFlags.NonPublic);
            bool centered = field != null && (bool)field.GetValue(layer);
            var sr = layer.GetComponent<SpriteRenderer>();
            if (!centered && cam != null)
            {
                var p = layer.transform.position;
                layer.transform.position = new Vector3(cam.transform.position.x, p.y, p.z);
            }
            if (sr != null && sr.drawMode == SpriteDrawMode.Tiled)
                sr.size = new Vector2(Mathf.Max(sr.size.x, width * 2f + 60f), sr.size.y);
            if (theme == null || sr == null) continue;
            if (layer.name == "Sky" && theme.sky != null) sr.sprite = theme.sky;
            else if (layer.name == "Far") sr.color = theme.farTint;
            else if (layer.name == "Mid") sr.color = theme.midTint;
        }
    }

    // ---------- cổng ra ----------

    private void BuildExit(LevelMessageUI message)
    {
        var go = new GameObject("LevelExit");
        go.transform.SetParent(contentRoot, false);
        go.transform.position = new Vector3(layout.exitX, layout.exitY, 0f);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(1.2f, 3f);
        box.offset = new Vector2(0f, 1.5f);
        SpriteRenderer sr = null;
        if (registry.exitGate != null)
        {
            sr = NewRenderer(go.transform, "Visual", registry.exitGate, -4, Color.white);
            float k = ExitHeight / registry.exitGate.bounds.size.y;
            sr.transform.localScale = new Vector3(k, k, 1f);
            sr.transform.localPosition = new Vector3(0f, ExitHeight * 0.5f, 0f);
        }
        Exit = go.AddComponent<LevelExit>();
        Exit.Init(layout, Encounter, sr, message);
    }

    // ---------- vùng chết ----------

    private void Update()
    {
        if (layout == null) return;
        float deathY = layout.deathY;
        if (player != null && player.Health != null)
        {
            var body = player.Rigidbody;
            if (!player.IsDead && player.transform.position.y < deathY)
                player.Health.TakeDamage(player.Health.Current);
            else if (player.IsDead && body != null && body.position.y < deathY - 1f)
            {
                // chờ DeadState hồi sinh ở checkpoint — giữ xác khỏi rơi mãi
                body.velocity = Vector2.zero;
                body.position = new Vector2(body.position.x, deathY - 1f);
            }
        }
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var enemy = enemies[i];
            if (enemy == null) { enemies.RemoveAt(i); continue; }
            if (enemy.isActiveAndEnabled && enemy.Health != null && enemy.Health.IsAlive && enemy.transform.position.y < deathY)
                enemy.Health.TakeDamage(enemy.Health.Current);
        }
    }
}
