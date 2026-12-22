# StickFigure — hướng dẫn project

Game hành động 2D side-scroll (stick figure): chạy, nhảy, leo, bám tường, dash, slide; 3 vũ khí: Fighter, Sword (combo cận chiến), Bow (giữ kéo dây / thả bắn); enemy AI cận chiến.

- **Unity** 2022.3.62f2 · Android · **Input System** 1.14 (không dùng `UnityEngine.Input`) · TextMeshPro · DOTween (Plugins)
- **Framework nội bộ** (`Assets/_GamePlay/Framework`, namespace `Kore.Utils.Core`): `Service` (service locator), `ObjectPool`, `ObserverService`, `SaveGame`, `PopupBase`
- **Backlog kỹ thuật**: `BACKLOG.md` (mã task `FIX/SM/CB/DC/AN/EN/GS/OR-xx`, bảng tiến độ, mục "Cần play-test")

## Cấu trúc thư mục

```
Assets/_GamePlay/
  Scripts/
    Player/        PlayerController, PlayerStateMachine, State + State/*, AnimationController,
                   PlayerAnimationAttack (nhận animation event), PlayerInputHandler, PlayerStatsSO
    Combat/        AttackData(SO), Hitbox, Arrow, WeaponManager, WeaponAttackManager, WeaponDataSO,
                   MeleeAttackHandler, BowAttackHandler + BowTuning/BowMath, Shield, Team, DamagePopupSpawner, Effect/*
    Health/        Health, Damageable, Death, InvulnerabilityBlink
    Enemy/         EnemyController, EnemyDataSO, EnemyAttackSO, EnemyAnimator, States/*,
                   EnemyShooter/Projectile, EnemyHazardCaster/GroundHazard, EnemySummoner, EnemyGuard,
                   BossEncounter  (Enemy.cs = bia tập, không có AI)
    StateMachine/  StateMachine<TState>, IState (dùng chung player + enemy)
    Debug/         DebugCheatPanel
  Framework/       Bootstrap, PrefabRegistrySO, Service, Pool, Observer, ...
  Data/            PlayerStats, PrefabRegistry, Enemy/*Data
  DataCombat/      <Weapon>/<Weapon>WeaponData + *AttackData, Enemy/*AttackData
  Prefabs/         Bootstrap, Arrow, DamagePopup, ghostSpawn, UI/HUD (+ BossBar),
                   Enemy/{MeleeEnemy, Axeman, Knight, Stalker, Demon, Unmaker, Imp}, Enemy/Projectiles, Enemy/Hazards
  Anim/Animation/  <Weapon>/{state}_{Weapon}.anim
  Anim/Enemies/    <Name>/{anim}_{Name}.anim + Animator<Name>.controller (sinh tự động)
  Art/Enemies/     <Name>/{id}_{anim}_{nn}.png + {id}_manifest.json, FX/ (sinh từ Art/EnemyConcepts)
  Editor/          asmdef StickFigure.Editor — EnemyArtImporter
Tools/ArtPipeline/ build.py: sprite sheet AI-gen -> frame PNG sạch (Python, ngoài Assets)
```

## Kiến trúc

### Player
- `PlayerController` giữ component + helper di chuyển; logic nằm trong state. `PlayerStates` tạo mỗi state **1 lần** (`player.States.Idle`...), không `new` state khi chuyển.
- `PlayerStateMachine` bọc `StateMachine<State>`: chặn `ChangeState` lồng trong Enter/Exit, cảnh báo (Editor) khi đổi state nhiều lần / frame. **Luôn `return` ngay sau `ChangeState`** trong Update. `State.ChangeState` bỏ qua khi state gọi không còn là state hiện tại (vd đã bị đòn chí mạng đẩy sang Dead — FIX-16).
- State cha: `GroundedState` (Idle, Run, Land), `AirborneState` (Jump, Fall) gom transition chung. Thứ tự `if` = độ ưu tiên.
- Bị đánh: `Damageable.OnDamaged` → `HurtState` (`stats.hurtDuration`) → `StunState` nếu đang choáng → Idle/Fall; bật i-frame `stats.invincibilityDuration`.
- Hết máu: `Health.OnDeath` → `DeadState` (animation `death_{Weapon}`) → sau `stats.respawnDelay` gọi `PlayerController.Respawn()` (điểm hồi sinh: `SetSpawnPoint`). `Death` của Player để `deactivateOnDeath = false`.
- Input: `PlayerInputHandler` buffer nút 0.1s — dùng xong phải `Consume*()`. Coyote time qua `player.CanGroundJump`. Nhả nhảy sớm => `JumpState` cắt vận tốc × `stats.jumpCutMultiplier` (`LastJumpPressTime/ReleaseTime`); `FallState` kẹp `stats.maxFallSpeed`. Không đổi trọng lực / jumpForce mà không cập nhật `LevelLayout.JumpReach` + `build_levels.py`.
- Chỉ số: asset `Data/PlayerStats` (`PlayerStatsSO`), truy cập `player.stats.X`.
- Hình nhiều lớp: `CharacterSpriteLayers` (trên PlayerAnimation) là **nơi duy nhất ghi `SpriteRenderer.enabled`** của thân + lớp phủ, chạy cuối LateUpdate. Nguồn hình (vd `BowPoseRenderer`) **nộp mỗi frame** `SubmitBody` / `SubmitOverlay` — không nộp = thân theo Animator, lớp phủ trống (đổi state không để lại lớp cũ). Nhấp nháy bất tử chỉ đặt `Visible`. Không bật / tắt renderer của nhân vật ở chỗ khác.
- Trang bị (EQ-02): `CharacterSpriteLayers.Gear` (bộ `GearSet` trong `Resources/Gear/GearLibrary`, chọn qua `GearSelection`) đặt mũ / giáp / áo choàng theo điểm neo của sprite thân đang hiện. **Thêm / đổi frame thân player => chạy lại `python -I -B -X utf8 Tools/ArtPipeline/gear.py`** (test `GearLibraryTests` báo sprite thiếu neo). Không sửa tay `GearLibrary.asset` / `Art/Equipment/Gear`.
- Skin (EQ-03): mỗi bộ có bảng `from → to` (`GearSkin`) = frame AI vẽ lại mặc sẵn đồ + vũ khí (thân, lớp phủ tay / vũ khí `melee_ovl` / `bow_ovl`, mũi tên `arrow`), cùng canvas / pivot với sprite gốc. `CharacterSpriteLayers` đổi sprite thân + lớp phủ ở bước cuối; **tra bảng theo frame dùng `layers.SourceSprite`, không dùng `Body.sprite`** (đang hiện skin). Bộ / frame không có skin => vẽ đồ bằng code (EQ-02). Bảng skin mỗi bộ = asset `GearSkin` riêng ở `Resources/Gear/Skins/<set>` (GearLibrary không tham chiếu sprite skin), nạp khi mặc (`GearSet.SkinOf`); đổi bộ (`GearSelection.Set`) => `ReleaseSkin` bộ cũ + `Resources.UnloadUnusedAssets` 1 lần => chỉ bộ đang mặc trong RAM. Skin mỗi bộ đóng gói atlas V1 riêng `Art/Equipment/Skins/<set>/<set>.spriteatlas` (gear.py sinh, mesh Tight). Không giữ sprite skin ở object trong pool (mũi tên / bóng mờ trả sprite gốc / null khi thu hồi). FX theo bậc: `GearSet.fx` → `SkinFx` (Ember / Void), mũi tên `Arrow.ApplySkin`. Gen (ngoài git, `SpriteGenRuns/skins/`): AI (codex) chỉ vẽ frame NGUỒN — frame asset pack + ảnh nền cung không vũ khí (`bases/`, từ `bow/rig/build.py --bases`) — `gen_all.py <set>` (ref = nhân vật cắt sát + `design/<set>_canon2.png` + `<set>_weapons.png`, căn bằng `Tools/ArtPipeline/skin_fit.py`) → `qa_clip.py` / `--redo` → `derive.py <set>` (chạy lại rig `build.py --skin` / `melee.py --skin-dir` trên frame skin: cung / mũi tên / tay ngắm vẽ code theo `PALETTES` của bộ, lớp phủ cắt theo mặt nạ frame gốc) → `python -I -B -X utf8 Tools/ArtPipeline/skin_install.py SpriteGenRuns/skins` → `gear.py`. **Thêm / đổi frame thân, lớp phủ, mũi tên => gen / derive lại skin cả 3 bộ** (test `GearLibraryTests` báo thiếu).
- Chỉ số bộ (EQ-04): số ở `Resources/Gear/GearStats.asset` (chỉnh tay, không do gear.py sinh) → `GearSelection.Bonus` (bộ + `Level`). Áp ở: `PlayerController.ModifyDamage` / máu tối đa (gốc + UP-01 + bộ; đổi bộ không hồi máu), `GearCombat` (giảm damage nhận qua `Damageable.SetModifier` sau blocker; hút máu nghe `AnyDamaged` — tham số 3 = máu THẬT bị trừ; `GearCombat.ApplyTo` chí mạng / Burn lúc tạo `AttackData` của player).
- Giành bộ (EQ-05): `GearInventory` (sở hữu + bộ đang mặc, lưu `SaveNumber.GearOwned/GearEquipped`; test `MemoryGearStore`). Mặc thật = `GearInventory.Equip` (kiểm sở hữu, ghi save); `GearSelection.Set` chỉ đổi trong bộ nhớ (cheat / test). Iron / Ember bán ở tab GEAR của cửa hàng đền, Void trao ở `Health.OnDeath` boss màn có `rewardGear` (Level4, `LevelBuilder.HookFinalReward`).
- Mảnh + nâng cấp bộ (EQ-07): quái chết => `EnemyController.DropShards` (`GearInventory.ShardDrop`: boss 5–8 / tinh anh 50% / thường 8%) → `GearShardPickup` → `GearInventory.Shards`; nâng ở thẻ bộ (`GearInventory.TryUpgrade`, 100n xu + 3n mảnh), cấp lưu riêng từng bộ, `GearSelection.Level` theo bộ đang mặc.
- Kỹ năng bộ cấp 5 (EQ-08): `GearSkills` (`Current` theo bộ đang mặc ở cấp ≥ 5) — Iron chặn 1 đòn / 12s (`Damageable.AddFallbackBlocker` = xét sau parry / mọi blocker khác), Ember lan Burn 2u khi quái đang cháy chết (`BurnEffect.BurnedToDeath` + đòn kết liễu mang Burn; không dây chuyền), Void chí mạng hạ quái +5 máu.
- Màn hình trang bị (EQ-06): `GearPanel` (tab GEAR cửa hàng đền + trang GEAR menu chính), chân dung `Resources/Gear/Portraits/<set>.png` — **gen lại skin => chạy `python -I -B -X utf8 Tools/ArtPipeline/gear_portraits.py`**.
- Vừa đi vừa ra đòn (mọi vũ khí, `AttackState`): giữ D-pad trên đất => đi với `stats.attackMoveSpeedRatio × moveSpeed` (chung mọi vũ khí). Thân = `Data/WalkBodySet` (thân đi bộ không tay + vai, dùng chung); lớp tay + vũ khí: cung `BowPoseSet.walk`, cận chiến `Data/MeleeWalkSet` (frame combo gốc → lớp tách sẵn, `MeleeWalkRenderer`; frame đá không tách => không bước). Rig: `SpriteGenRuns/bow/rig/build.py` (thân, cung) + `rig/melee.py` (lớp cận chiến).

### Combat
- **Đòn đánh = `AttackData` (struct)** tạo từ `AttackDataSO` lúc ra đòn: crit roll 1 lần, `FinalDamage`, `sourceTeam`, `attackerPosition` (hướng knockback).
- **Melee**: animation event → `PlayerAnimationAttack.FighterAttack(int)` / `SwordAttack(int)` / `FighterAirAttack()` → `WeaponAttackManager.GetAttackData(weapon, step)` → `Hitbox.CheckHit`. Hitbox dedupe theo `IDamageable` (1 đòn trúng 1 mục tiêu 1 lần).
- **Cung (Ranged)**: **không dùng animation event** — `BowAttackHandler`: giữ nút = kéo dây (lực 0..1 theo `WeaponDataSO.bow.fullDrawTime`, clip `draw*` dài ≈ thời gian đó nên vị trí clip = lực), ngắm = rê ngón cái trên nút đánh (`AimDragButton` cùng object với OnScreenButton, chỉ về hướng muốn bắn, quay người theo phía rê; góc −15..90° trên đất, −75..90° trên không), không rê thì D-pad lên / xuống; góc được `BowAimAssist` nắn về mục tiêu lệch ≤ `assistCone` (giải quỹ đạo có trọng lực); thả = `PlayerAnimationAttack.FireArrow(origin, dir, charge)` + clip `shoot`. Hình theo góc: Animator phát `draw` / `shoot` (`airDraw` / `airShoot`) lấy nhịp, `BowPoseRenderer` thay sprite ở LateUpdate từ `Data/BowPoseSet` (bậc 15°); điểm xuất phát = vai (frame đang hiện) + tay theo hướng ngắm. Kéo dây / vừa bắn trên đất vẫn đi chậm (`stats.attackMoveSpeedRatio`, `AttackState.WalkWhileBow`): sprite chính = thân đi bộ không tay, `BowOverlay` (SpriteRenderer con, order +1) = lớp tay + cung đặt ở vai từng frame; ngắm một hướng đi hướng kia = đi lùi. Chạm nhanh = mũi yếu cầu vồng (`comboSteps[0]`), đầy dây = `chargedShot`: bay thẳng, xuyên `fullPierce`, cắm tường đứng thành bậc one-way (`Arrow`, tối đa `maxStuckArrows`). Trên không (`AirAttackState` mode Bow) rơi chậm `airHangTime` / lần rời đất; chạm đất lúc còn kéo => `AttackState` kéo tiếp, giữ lực. Vạch ngắm `BowAimPreview` (LineRenderer). Mũi tên va chạm bằng raycast giữa 2 frame (`targetLayer` Enemy, `stickLayer` Ground|Wall); cung luôn vẽ đè lên người.
- **Combo linh hoạt** (CB-19): giữ nút qua hết combo => đòn nặng `WeaponDataSO.heavyAttack`; hất tung trúng mở `player.AirCombo` (`ComboWindow`, 1 lần) => đánh trên không = chuỗi `airCombo` (≤ `airComboMaxSteps`); rời combo bằng dash / slide hoặc sau đòn đặc biệt => `MeleeAttackHandler.HoldCombo` (ân hạn `comboResumeGrace`) giữ bước combo. Ra đòn tự quay + lướt về quái gần nhất (`AttackAssist`, CB-18).
- **Nhận damage**: `Damageable.TakeDamage` theo thứ tự: chết / i-frame / cùng team → bỏ qua · `IDamageBlocker` (Shield) chặn → `OnBlocked` · trừ `Health` → `OnDamaged`. Popup, knockback, status effect, Hurt đều **nghe `OnDamaged`**, không gọi trực tiếp.
- **Đỡ đòn (CB-20)**: `PlayerParry` (tự gắn) chặn đòn có `AttackData.parryable` (chỉ `EnemyController` gán cho đòn cận chiến, kèm `attacker`) nếu chạm ATTACK trong `stats.parryWindow`; quái bị `Parried(stun)`. Đòn mới của quái muốn đỡ được phải đi qua hitbox trong `EnemyController` (đạn / hazard không đỡ). Bộ đếm combo `ComboHUD` nghe `Damageable.AnyDamaged` (static).
- **Status effect**: kế thừa `StatusEffect` (Stun, Burn, Freeze), tự bật theo `AttackData.effectType` + `effectDuration`, tự dọn khi object tắt. Knockback không phải effect — luôn theo `knockbackForce`.
- Damage & máu dùng **`int`** ở mọi nơi.

### Enemy
- `EnemyController` + `StateMachine<EnemyState>`: Patrol → Chase → Attack → Hurt / PhaseChange / Taunt / Dead. Chỉ số trong `EnemyDataSO`, mỗi đòn là 1 `EnemyAttackSO` (Telegraph → Active với các mốc `hitTimes` → Recovery; chọn theo tầm / phase / cooldown / weight). Choáng / đóng băng ⇒ đứng yên (đang ra đòn thì bị ngắt).
- Animation: `EnemyAnimator` ở child Visual, `Play("smash")` → state `smash_{animSet}` (clip sinh bởi EnemyArtImporter). Thiếu state ⇒ bỏ qua, state vẫn chạy theo timer.
- Damage của đòn: `EnemyAttackSO.damage` + hitbox (`attackHitbox` hoặc theo tên trong `namedHitboxes`). Đạn / vùng nguy hiểm / triệu hồi: component implement `IEnemyAttackHandler` nhận mốc trúng.
- Phase (`EnemyDataSO.phases`, ngưỡng % máu giảm dần): qua ngưỡng ⇒ `EnemyPhaseChangeState` (bất tử + animation), rồi đổi tốc độ / nhịp đánh / idle / màu; đòn lọc theo `minPhase..maxPhase`.
- Prefab `Prefabs/Enemy/MeleeEnemy`: **giữ `EnemyController` đứng trước các StatusEffect** trong danh sách component (thứ tự nghe `OnDamaged`). Màu sprite chỉ đổi qua `EnemyController` (phase × tô báo hiệu × mờ xác).
- Chết: `EnemyDeadState` phát `death` + mờ dần `corpseLinger`; `Death.DespawnDelay` (EnemyController tự gán) chờ xong mới `Recycle` về pool. `Health`, `Damageable`, effect, `Shield` tự reset khi Spawn lại.
- Chase lên kế hoạch 1 đòn (hết cooldown, tầm tối thiểu ≤ khoảng cách) rồi tiến tới tầm của nó; bị tường / vực chặn thì dùng đòn đang trong tầm. Đánh xa: `keepAwayDistance` (lùi khi bị áp sát) + đòn `Retreat`.
- Mốc trúng của đòn còn kích hoạt: `EnemyShooter` (`projectile`: từ muzzle hoặc rơi trên đầu mục tiêu), `EnemyHazardCaster` (`hazard`: `GroundHazard` báo trước → gây damage), `EnemySummoner` (`summon`, giới hạn `maxSummons`). `EnemyGuard` + `guardFront`: chặn đòn phía trước lúc ra đòn đỡ.
- Boss: `BossEncounter` (object có trigger trong scene, tham chiếu boss) cho boss ngủ tới khi player vào → bật `arenaWalls`, event `Started` → `BossHealthBar` (HUD) hiện. Boss chết → `Ended`; player chết → boss reset về chỗ cũ đầy máu. Scene: `Scenes/SampleScene` (enemy thường x 9–23 → Demon x≈30.5–41.5 → Unmaker x≈42.5–52.3, tường `WallEnd` cuối map x=57).

### Nội dung màn (LV-01)
- `Scripts/Level/`: `HazardDamage` (damage vùng phe Neutral, cooldown mỗi mục tiêu), `SpikeTrap`, `Pendulum`, `CrumblePlatform`, `ArrowTurret`, `CheckpointShrine` (SetSpawnPoint + hồi máu), `Breakable` (thùng / hũ / thùng nổ, rơi `HealthPickup`, mảnh `DebrisPiece`), `BowTarget` (chỉ nhận `AttackData.projectile`) + `Gate`. Prefab ở `Prefabs/Level/`, data damage `DataCombat/Level/`. Vật phá được / bia / tháp đặt layer Enemy để hitbox & mũi tên quét trúng.
- Enemy đặc biệt (`Scripts/Enemy/Special/`): `TowerShield` (Khiên thủ, chặn phía trước, mũi kéo đầy xuyên), `EnemyBombThrower` + `EnemyBomb` + `FirePool` (Lính ném bom), `CeilingAmbush` (Nhện treo trần, `EnemyController.Suspended`), `SelfDestruct` (Lính tự nổ, chết cũng nổ). Prefab `Prefabs/Enemy/{Shieldbearer,Bomber,Spider,Exploder}`.
- Tinh anh: `EnemyController.forceElite / eliteChance` + `PrefabRegistrySO.elite` (`Data/EliteSettings`): máu / damage / cỡ nhân, viền cam đỏ nhấp nháy, chết rơi bình máu.
- SampleScene: nội dung dưới `LevelContent` (x 15–29.6 + đền x42). Đoạn x 0–14 để trống cho PlayMode test (thang x≈12.4, điểm test x=4).

### Màn chơi (LV-02)
- `Scenes/Level1`..`Level8` = bản sao SampleScene (Act II: Level5 Demon bậc 3, Level6 Unmaker bậc 2, Level7 Unmaker bậc 3, Level8 boss AshKing bậc 4 = màn cuối; > 4 màn => menu 2 hàng thẻ) (theme nền mỗi màn: `theme` trong json → `LevelRegistry.themes`); `LevelBootstrap` (sceneLoaded) dựng màn khi có `Resources/Levels/<scene>.json`: tắt `Map` / `LevelContent` / enemy đặt sẵn, dựng terrain + prefab theo `Resources/Levels/LevelRegistry.asset` (key → prefab, yOffset), cổng ra mở khi boss chết thật. SampleScene không bị đụng.
- Sửa màn ở `Docs/levels/build_levels.py` (`python -I -B -X utf8 Docs/levels/build_levels.py`, tự kiểm luật — bản C# `LevelLayout.Validate`: bậc ≤ 2, hố ≤ 3, checkpoint trước boss (điểm hồi sinh cách ≤ 55u, tối đa max(3, dài ÷ 50) đền), bệ / đồ / quái nhảy tới được theo `LevelLayout.JumpReach` (PlayerStats jumpForce 13, moveSpeed 5, trọng lực 9.81×4), quái cách mép rơi / bẫy ≥ 2, bia trước cổng bắn được, đấu trường ≥ 18), không sửa tay json. Terrain `platform` = bệ một chiều (`PlatformEffector2D`; `GroundCheck` bỏ qua khi đang bay lên, không coi là tường); `block` = khối đặc.
- Bậc boss (LV-07): `bossTier` trong json (`build_levels.py` `boss_tier`) → `EnemyController.SetTier` (máu +50% / damage +25% mỗi bậc trên 1); `rewardGear` = bộ trao khi hạ boss màn đó lần đầu.
- Boss chỉ có ở 1 màn (AshKing, EN-19) không đặt trong scene: `LevelBuilder.SpawnBossArenaIfMissing` dựng prefab key `<boss>Arena` của `LevelRegistry` (BossEncounter + boss con) — boss mới làm vậy, không sửa SampleScene.
- Đấu trường boss dựng bằng code ở `arenaMinX..arenaMaxX` của json (sàn −2.27, ~20u): `LevelBuilder` dời BossEncounter + boss của scene vào (`Relocate`, `UseArena` = biên Teleport, bỏ tường đỏ), 2 cột đá `ArenaPillars` (tile tường, layer Wall) trồi khi `Started`, hạ khi `Ended`. Sửa SampleScene ⇒ copy lại Level1..4.unity (giữ `.meta`). Chuyển scene qua `LevelBootstrap.LoadScene`.

### Cooldown, âm thanh, juice
- Skill có cooldown (`PlayerStats` `*Cooldown`): kiểm `player.SkillReady(PlayerSkill.X)` trước khi vào state / đòn, `player.StartCooldown(...)` khi dùng. Overlay nút do `TouchControls` dựng lúc chạy.
- Âm thanh: `Sfx.Play(SfxId.X, pos)` (thêm / đổi âm: giá trị `SfxId` mới ở cuối + công thức lớp trong `Tools/Audio/sfx_import.py` từ bản thu CC0 ở `Tools/Audio/sources/` rồi chạy lại — ghi WAV + `Resources/AudioLibrary.asset`, giữ GUID; nhạc + `fire_loop` vẫn tổng hợp bằng `sfx_gen.py`). `AudioService` tự tạo, không cần đặt vào scene.
- Rơi đồ (IT-02): `EnemyDataSO.drops` (`LootDrop`) tung lúc chết (`EnemyController.DropLoot`; minion triệu hồi `NoLoot`) → prefab trong `PrefabRegistrySO` (`healthPickup` / `coinPickup` / `powerCharmPickup`), đều kế thừa `Pickup` (bật ra, rơi, hút về `PlayerController.Active`). Xu `player.Coins` (lưu qua `SaveGameUpgradeStore`), bùa `player.Power` (nhân damage ở `PlayerAnimationAttack`); HUD `LootHUD` do `PlayerHUD` dựng. Xu × hệ số màn (EC-01: `coinMultiplier` trong json → `LootTable.CoinMultiplier`, gộp ≤ 6 đồng `CoinPickup.Value`); đổi bảng rơi / thêm màn => test `CoinEconomyTests` kiểm xu kỳ vọng cả lượt.
- Nâng cấp ở đền (UP-01): `player.Upgrades` (`PlayerUpgrades` + `UpgradeTable`: máu tối đa, ô bình, damage, hồi chiêu; lưu `SaveNumber.Upgrade*`). Damage đòn player đi qua `player.ModifyDamage`. Cửa hàng `UpgradeShop` (PlayerHUD dựng) hiện khi đứng ở đền đã thắp (`CheckpointShrine.Nearby`), mở = dừng game. Test PlayMode dùng `MemoryUpgradeStore` (`UpgradeStoreIsolation`), không đụng save thật.
- Bình máu: nhặt `HealthPickup` => `player.Potions` (`PotionPouch`), uống qua `player.TryUsePotion()` (nút `PotionButton` do `PlayerHUD` dựng lúc chạy, PC phím H).
- Rung máy: `Haptics.Pulse(ms)` (`Scripts/Juice/`, tự giới hạn nhịp, tắt bằng nút VIBRATION — `Haptics.Enabled`). Máu thấp: `LowHealthVignette` (PlayerHUD dựng). Camera nhìn trước theo hướng chạy: `CameraFollow.runLookAhead`.
- Juice đòn đặc biệt: `Scripts/SpecialFx/` (`ComboFx` theo `PlayerAnimationAttack.CurrentSpecial`, `HitFlash`, `CameraPunch`, `LineFx`).
- Quái Act II (EN-20..22): bay = `EnemyDataSO.flying` (hover / bob, trọng lực 0 khi sống; đòn `Dive`), khiên = `EnemyWardCaster` + `WardShield` (gate `IEnemyAttackGate`: đòn chỉ chọn khi dùng được), độn thổ = đòn movement `Burrow` (`EnemyBurrow`, `emergeAnim`). Quái bay trong màn: key trong `LevelLayout.FlyingEnemyKeys` + `build_levels.py FLYING_KEYS` (miễn luật nền / tầm / mép), `LevelRegistry.yOffset` cho độ cao.
- Boss: hành vi chọn đòn bằng data trong `EnemyAttackSO` (trọng số tình huống, `heightReach`, `followUps`, `feintInto`, `teleportMode`) + `EnemyDataSO` (counter*, jitter, maxChainLength).

### Menu & UI dựng bằng code
- `Scenes/MainMenu` (index 0 trong build, dựng lại bằng menu `Tools/Levels/Build Main Menu Scene`) chỉ có camera + `MainMenuUI`. Danh sách màn + màn đã mở: `LevelProgress` (thêm màn mới => thêm tên vào `Levels`). Qua cổng `LevelExit` => `MarkCleared`; màn cuối => về menu.
- UI runtime (menu, `PauseMenu`, `UpgradeShop`, `TutorialHints`) dựng bằng `UiKit`; `PlayerHUD` tạo theo thứ tự gợi ý → cửa hàng → tạm dừng (sau = phủ trên). Bảng mở = `Time.timeScale = 0`, không mở chồng khi game đã dừng.
- Gợi ý mới: thêm vào `TutorialHints.Hints` + điều kiện trong `Detect()`.

### Service & prefab
- `Bootstrap` (prefab trong scene) đăng ký `Service.Set<Bootstrap>` và `Service.Set<PrefabRegistrySO>`. Lấy prefab runtime: `Service.Get<PrefabRegistrySO>().hitFx`.
- Spawn/huỷ object lặp lại (đạn, popup, ghost, enemy) qua `ObjectPool.Spawn/Recycle`, không `Instantiate/Destroy`.

## Quy ước

| Chủ đề | Quy ước |
|---|---|
| Tên clip / state Animator | `{state}_{Weapon}` (vd `run_Sword`), combo `attack{n}_{Weapon}`, trên không `airAttack_{Weapon}`; cung `draw/shoot_Bow`, `airDraw/airShoot_Bow` (hình theo góc: `BowPoseSet`). `AnimationController` log lỗi nếu thiếu state |
| Tham số `int` của animation event đòn đánh | `0` = đòn trên không, `1..N` = bước combo (khớp `WeaponDataSO.comboSteps`) |
| Rigidbody2D nhân vật | `Interpolate` (physics 50Hz vs camera mỗi frame — tắt là bị rung) |
| Animation đòn đánh | `PlayAttack`/`PlayAirAttack` luôn phát lại từ đầu (`Play(hash, 0, 0)`) |
| Team | `Damageable.team`: Player / Enemy / Neutral. Đòn mang `sourceTeam`; cùng team không trúng nhau |
| Layer | 6 Player · 7 Enemy · 8 Ground · 9 Ladder · 10 Wall. `Hitbox.targetLayer` lọc va chạm |
| Cheat | `DebugCheatPanel`: F1 Fighter · F2 Sword · F3 Bow (chỉ Editor / Development Build) |
| Asset | Di chuyển / đổi tên asset **trong Unity** (hoặc qua MCP) để giữ GUID trong `.meta` |
| Ngôn ngữ | Comment tiếng Việt, identifier tiếng Anh |

## Cách làm thường gặp

**Thêm đòn combo cho vũ khí cận chiến**: thêm `AttackDataSO` vào `comboSteps` của `<Weapon>WeaponData` → tạo clip `attack{n}_{Weapon}` + state cùng tên trong Animator → animation event gọi `FighterAttack`/`SwordAttack` với int = `n`. Số đòn combo tự theo `comboSteps.Count`.

**Thêm vũ khí mới**: thêm giá trị `WeaponType` → tạo `WeaponDataSO` (`attackStyle`, `comboSteps`, `airAttack`; Ranged: `projectile`, `chargedShot`, `bow`) → thêm vào list `weapons` của `WeaponAttackManager` trên Player → tạo đủ clip `{state}_{Weapon}` (idle, run, jump, fall, land, dash, slide, climb, wallSlide, hit, attack..., airAttack). Melee cần thêm hàm event + hitbox trong `PlayerAnimationAttack`.

**Thêm loại enemy**: dựng art (mục dưới) → tạo `EnemyDataSO` + mỗi đòn 1 `EnemyAttackSO` (+ `AttackDataSO` damage) → duplicate prefab enemy có sẵn, gán data, `EnemyAnimator.animSet` = tên nhân vật, controller `Animator<Name>`, chỉnh hitbox / collider theo sprite. Hành vi mới: ưu tiên làm bằng data (đòn, phase); cần logic riêng thì thêm `IEnemyAttackHandler` hoặc `EnemyState`.

**Dựng lại / thêm art enemy** (từ sprite sheet trong `Art/EnemyConcepts`): sửa cấu hình sheet trong `Tools/ArtPipeline/build.py` (toạ độ = pixel sheet gốc: `band` mỗi animation, nền ca rô `tones`/`period`, vùng xoá nhãn) → `python -I -B Tools/ArtPipeline/build.py <Name> --preview <thư mục>` (soi ảnh preview: cột cuối là onion skin) → `refresh_unity` → menu **Tools/Enemies/Import Enemy Art** (pivot/PPU + clip `{anim}_{Name}` + controller). Không sửa tay PNG trong `Art/Enemies` (bị ghi đè lần build sau). Thêm / đổi đòn dùng tư thế báo hiệu mới → khai báo chuỗi `align.chains` (vd `['tellX', 'x']`) để pipeline căn chỗ nối; đòn kết thúc lệch chỗ được tự tính `endShift` (root shift, importer ghi vào prefab).

**Art player cung** (WP-02): ghép trên frame pistol gốc của asset pack (khớp tuyệt đối thân người / nhịp với vũ khí cũ) — `python -I SpriteGenRuns/bow/rig/build.py [--preview x.png]`: trạng thái di chuyển = frame pistol (thứ tự + nhịp clip súng cũ, `rig/gun_clips.json`), xoá súng, gắn cung nghiêng 30° vào tay, tay nắm đúng giữa cung (cung 92px để không thõng thấp); tư thế ngắm theo góc (bậc 15°, `AIM` trong build.py) = frame bắn gốc, tay vẽ lại nét 7px quay quanh vai; cung / dây / mũi tên vẽ bằng code (cùng viền đen), cung luôn đè lên người. Đi lúc kéo dây: 8 frame đi bộ gốc xoá tay (`bow_walkbody_*`) + lớp tay/cung theo góc (`bow_ovl_*`, 384px, tâm = vai). Ghi thêm `rig/aimset.txt` (nạp vào `Data/BowPoseSet`). Ghi `Art/Player/Bow/bow_*.png` + `rig/frames.json` (clip dựng theo file này; ref pistol ở `SpriteGenRuns/bow/ref_pistol/`). Không dùng sprite-gen theo row cho player — mỗi row lệch nét / tỉ lệ.

**Atlas sprite player** (PF-01): mọi frame player (`Fighter sprites`, `Sword sprites`, `Art/Player/Bow`, `Art/Player/Melee`) đóng gói vào Sprite Atlas V1 `Art/Player/PlayerSprites.spriteatlas`, Mesh Type Tight (Full Rect = đóng gói cả canvas 512, atlas vô dụng). **Thêm / đổi frame player => chạy lại `python -I -B -X utf8 Tools/ArtPipeline/player_atlas.py`** (frame ở thư mục mới => thêm vào `FOLDERS`); test `PlayerAtlasTests` báo sprite chưa Tight / ngoài atlas. Không đọc `sprite.texture` / `textureRect` của sprite player lúc chạy (là trang atlas).

**Art gen bằng sprite-gen** (EN-13, run ở `SpriteGenRuns/` ngoài git): mỗi enemy 1 run GPT image rows (`prepare` → `gen-set` → `extract`) → `python -I -B -X utf8 Tools/ArtPipeline/from_run.py <Name> SpriteGenRuns/runs/<id> --height <u> --chains tellX:x,...` (chuẩn hoá cỡ giữa row, căn chỗ nối, giữ `FX/`; `--scale state=s` đặt tay; `--upscale N` = phóng Real-ESRGAN anime ×N, PPU ×N — `Tools/ArtPipeline/upscale.py`, exe ở `~/Tools/realesrgan`, ngoài repo; hiện KHÔNG dùng cho enemy nào, xem FIX-13) → Import Enemy Art. Đổi chiều cao ⇒ chỉnh collider / hitbox prefab + soi `hitTimes`.

**Thêm status effect**: thêm giá trị vào `AttackEffect` (**số mới, không dùng lại số cũ** — asset serialize theo số) → class kế thừa `StatusEffect` (override `EffectType`, `Begin/End` hoặc `Tick`) → gắn component cho object nhận effect.

## Quy trình làm việc (Claude / Unity MCP)

- User thường mở **nhiều Unity Editor** cùng lúc: trước khi dùng Unity MCP luôn đọc `mcpforunity://instances` và `set_active_instance` đúng **StickFigure** (`D:/Unity/StickFigure`), xác nhận lại `Application.dataPath` trước khi sửa.
- Sau khi sửa script: `refresh_unity` (mode `force` nếu có file mới) → `read_console` lỗi → mới dùng type mới.
- Test: EditMode test ở `Assets/Tests/EditMode` (asmdef `StickFigure.Tests.EditMode`) — chạy sau khi sửa logic combat / state machine / health. PlayMode test (vật lý thật, load `SampleScene`) ở `Assets/Tests/PlayMode` (asmdef `StickFigure.Tests.PlayMode`). Unity đóng thì chạy batchmode: `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode|PlayMode -testResults <xml>` (không `-quit`).
- Editor không chạy frame khi mất focus: test logic bằng `execute_code` gọi trực tiếp method / `Update`, cảm giác chơi để user tự play-test (ghi vào bảng "Cần play-test" trong `BACKLOG.md`).
- Mỗi task backlog xong → cập nhật `BACKLOG.md` + **1 commit riêng** (message bắt đầu bằng mã task) + push `origin main`. Không commit `Assets/_GamePlay/Art/EnemyConcepts/` (concept art của user) trừ khi được yêu cầu.

## Skill name map (canonical → project)

| Canonical (unity-skills) | Project |
|---|---|
| `AppBootstrap` / `GameBootstrap` | `Bootstrap` (prefab, `Service.Set` trong `Awake`) |
| Prefab registry | `PrefabRegistrySO` |
| `GameFlowService`, `ProgressionService`, `CurrencyService`, `AudioService` | chưa có (GS-01..04) |
