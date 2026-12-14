# EN-19 — Boss mới "The Ash King" (Level8) — kế hoạch

User chọn hướng "Vua Tro" (2026-12-14): vua khổng lồ đá vỏ chai nứt dung nham, vương miện lửa, quyền trượng-búa.
Không trùng 5 concept có sẵn (Unmaker / Demon / Knight / Axeman / Stalker). Chỉ Level8 dùng.

## Làn A — art (subagent, không Unity)
- sprite-gen codex: base still → run `SpriteGenRuns/runs/ashking` → gen-set → extract → QA → `from_run.py AshKing ... --chains tellSlam:slam,tellCharge:charge`
- State: idle 4 · walk 6 · hit 3 · death 6 · tellSlam 3 · slam 6 · tellCharge 3 · charge 6 · cast 5 · summon 5 · swing 6 · roar 5
- Ra: `Assets/_GamePlay/Art/Enemies/AshKing/` + manifest. Báo frame trúng từng đòn, cỡ thân, tầm trượng.

## Làn B — code / data (Unity batchmode, sau làn A)
1. `LevelBuilder.SpawnBossArenaIfMissing` (ĐÃ VIẾT): scene không có boss `layout.boss` => Instantiate `LevelRegistry` key `<boss>Arena`.
2. Import Enemy Art (menu Tools/Enemies/Import Enemy Art, batchmode `-executeMethod`) → clip `{anim}_AshKing` + `AnimatorAshKing.controller`.
3. Editor script tạm (batchmode) tạo:
   - `Data/Enemy/AshKingData.asset` (copy DemonData; maxHealth ~600 trước bậc 4 => ×2.5; chaseSpeed 2.0; drops xu 12–16 + bình; phases 0.6 roar / 0.3 roar; animRun = walk/charge)
   - Đòn `Data/Enemy/Attacks/AshKing/`: Swing (melee, swing), Slam (tellSlam→slam, hazard sóng tro dọc sàn = `EnemyHazardCaster` + GroundHazard prefab có sẵn), Charge (tellCharge→charge, lao như DemonCharge), EmberRain (cast, `EnemyShooter` projectile rơi trên đầu mục tiêu — dùng projectile có sẵn), Summon (summon Imp, `EnemySummoner`, maxSummons 2, minPhase 1).
   - Damage `DataCombat/Enemy/AshKing/*Damage.asset`.
   - Prefab `Prefabs/Enemy/AshKing.prefab` (duplicate Demon.prefab: EnemyAnimator.animSet = AshKing, controller, collider / hitbox theo cỡ) + `Prefabs/Enemy/AshKingArena.prefab` (BossEncounter trigger, displayName "THE ASH KING", boss = con AshKing).
   - `LevelRegistry` thêm key `AshKingArena`; `build_levels.py` Level8 `boss='AshKing'` (KEYS / luật nếu cần), chạy lại.
4. Test: EditMode (Level8 boss = AshKing, key AshKingArena có prefab có BossEncounter + EnemyController, mọi clip của đòn có trong controller); PlayMode `LevelArenaPlayTests` Level8 đã có (boss dời vào đấu trường) + test boss AshKing ra đủ các đòn (gọi thẳng attack / không lỗi), boss chết => cổng mở.
5. BACKLOG EN-14 + Cần play-test, CLAUDE.md, commit + push, APK.
