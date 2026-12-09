# T-015 Pixel Gothic Runner — 架构设计与资产扫描清单

## 1. `OpusAssets` 实测扫描清单（PPU = 32）

| 文件名 | 实际尺寸 | 单帧 / 网格 | Filter | Pivot / 9-Slice | 行内容说明 |
| --- | --- | --- | --- | --- | --- |
| `Player_Sheet.png` | `384x640` | `64x64` (`6x10`) | Point | `(0.5, 2/64)` | Idle(4), Run(6), Jump(2), Fall(2), Dash(3), Attack1(4), Attack2(4), Attack3(4), HeavyAttack(4), Hit(2) |
| `Enemy_Melee.png` | `256x320` | `64x64` (`4x5`) | Point | `(0.5, 2/64)` | Idle(4), Move(4), Attack(4), Hit(2), Death(4) |
| `Enemy_Ranged.png` | `256x256` | `64x64` (`4x4`) | Point | `(0.5, 2/64)` | Idle(4), Shoot(4), Hit(2), Death(4) |
| `Projectile.png` | `16x16` | Single | Point | `(0.5, 0.5)` | 诅咒飞弹 |
| `Boss_Elite.png` | `512x768` | `128x128` (`4x6`) | Point | `(0.5, 2/128)` | Idle(4), Move(4), AttackA Slam(4), AttackB Sweep(4), Hit(2), Death(4) |
| `Level_Tileset.png` | `128x96` | `32x32` (`4x3`) | Point | `(0.5,0.5)` / 行3 `(0.5,0)` | Ground L/M/R, Wall, Wood/Stone Platform, Torch, Chain, Pillar, Chest, NPC |
| `Icons_Sheet.png` | `128x96` | `32x32` (`4x3`) | Point | `(0.5, 0.5)` | 6 武器 + 2 防具 + 2 饰品 + 2 药水 |
| `UI_Frames.png` | `160x128` | 4 slices | Point | `UI_BarFull` 9-slice `(24,6,24,6)` | `UI_CapLeft`, `UI_Mid`, `UI_CapRight`, `UI_BarFull` |
| `BG_Far.png` | `1920x1080` | Single | Bilinear / Repeat | `(0.5, 0.5)` | 远景暗黑教堂与天空（视差 0.15） |
| `BG_Mid.png` | `1920x1080` | Single | Bilinear / Repeat | `(0.5, 0.5)` | 中景厚涂残垣立柱与雾带（视差 0.45） |
| `BG_Near.png` | `1920x1080` | Single | Bilinear / Repeat | `(0.5, 0.5)` | 近景暗角藤蔓与余烬（视差 1.18） |

## 2. 事件驱动解耦架构

```text
PlayerMotor2D / PlayerCombat ──┐
EnemyBase / BossAI ────────────┼──▶ GameEvents (C# Static EventBus) ──┬──▶ GameHudUI / InventoryWindowUI
PlayerProgression / Inventory ─┤                                        ├──▶ AudioManager (BGM Crossfade + SFX)
QuestManager / ZoneTrigger2D ──┘                                        └──▶ HitstopAndShakeManager / CameraController2D
```

- **Core (`Assets/Scripts/Core/`)**: `GameTypes`, `GameEvents`, `SpriteSheetAnimator`, `SpriteRimAndFlash`, `HitstopAndShakeManager`, `CameraController2D`.
- **Player (`Assets/Scripts/Player/`)**: `PlayerMotor2D` (Coyote Time, Jump Buffer, Double Jump, Wall Slide/Jump, Dash i-frames, One-way Platform Drop-Through), `PlayerHealth`.
- **Combat (`Assets/Scripts/Combat/`)**: `IDamageable`, `PlayerCombat` (3-hit combo, Heavy/Air Plunge, Parry/Deflect), `CursedProjectile`.
- **Progression (`Assets/Scripts/Progression/`)**: `EquipmentItemSO`, `PlayerProgression`, `InventoryEquipmentManager`.
- **AI (`Assets/Scripts/AI/`)**: `EnemyBase`, `MeleeGhoulAI`, `RangedCultistAI`, `ExecutionerBossAI`.
- **World (`Assets/Scripts/World/`)**: `ParallaxLayerController`, `QuestManager`, `ZoneTrigger2D`, `CheckpointShrine`, `LootChestInteractable`, `NpcInteractable`, `BossArenaGate`.
- **Audio (`Assets/Scripts/Audio/`)**: `AudioManager` (双 `AudioSource` 平滑 Crossfade 切换 Camp / Exploration / Combat / Boss)。
- **UI (`Assets/Scripts/UI/`)**: `UiFontProvider`, `GameHudUI`, `InventoryWindowUI`。
- **Editor (`Assets/Editor/`)**: `OpusAssetImporter`, `ProceduralAudioGenerator`, `Urp2DSetupUtility`, `ItemDatabaseCreator`, `DemoSceneBuilder`, `ProjectBootstrap`, `EditModeVerificationTests`。
