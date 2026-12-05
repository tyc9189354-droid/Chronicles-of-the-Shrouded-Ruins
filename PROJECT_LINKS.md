# 遮天墟紀 | 專案檔案關聯與依賴索引（PROJECT_LINKS）

> **強制開發流程（Pre-Edit Protocol）**：
> 本專案任何程式碼或資料的修改，**必須先查閱本文件**，確認目標檔案的：
> 1. **所屬層級（Layer / `.asmdef`）**（不可違反單向依賴）
> 2. **直接依賴（Depends On）與被依賴（Depended By）**
> 3. **EventBus 事件發布／訂閱關聯（Publishes / Subscribes）**
> 確認所有受影響的檔案後再進行修改；若新增檔案、型別或事件，須同步更新本文件。

---

## 一、 模組化健檢摘要（Modularization Audit）

| 項目 | 狀態 | 說明 |
| :--- | :--- | :--- |
| **五層 `.asmdef` 隔離** | ✅ 完整 | `Data` ← `Core` ← `Systems` ← `Engine` ← `View`，`View` 編譯期無法存取 `Systems`。 |
| **Systems 同層隔離** | ✅ 完整 | 11 個 System 之間 **0 直接程式碼引用**，完全透過 `EventBus` 與 `GameStateStore` 通訊。 |
| **Core / Systems 純 C#** | ✅ 完整 | 無 `MonoBehaviour`、`Time.deltaTime`、`SceneManager`、`GameObject` 依賴。 |
| **View 只讀隔離** | ✅ 完整 | 僅讀取 `GameStateStore.Snapshot` 與訂閱 `EventBus`，操作透過 `Ui*RequestEvent` 送回 `Engine`。 |
| **Data Schema 模組化** | ✅ 完整 | 9 種 `ScriptableObject` 皆繼承 `IdentifiableSO`（不可變 `string Id`）。 |
| **Data `.asset` 資產化** | ✅ 已完成 | 已於 `Assets/_Project/Data/Assets/` 建立 `Origins`、`Constitutions`、`Techniques`、`Treasures`、`Items`、`Enemies`、`WorldNodes`、`KarmaEvents` 共 24 個 `.asset` 資產，並提供 `Data/Editor/DefaultGameDataAssetGenerator.cs` 一鍵重建（`CultivationPaths` 亦由其或 `P4WorldSceneBuilder` 生成）；`Engine` 控制器優先讀取序列化 `.asset` 資產，僅於未指派時保留 Fallback。 |

---

## 二、 層級依賴總覽（`.asmdef`）

- `ShroudedRuins.Data` → `[]`
- `ShroudedRuins.Data.Editor` (`Editor`) → `ShroudedRuins.Data`
- `ShroudedRuins.Core` → `ShroudedRuins.Data`
- `ShroudedRuins.Systems` → `ShroudedRuins.Core`, `ShroudedRuins.Data`
- `ShroudedRuins.Engine` → `ShroudedRuins.Systems`, `ShroudedRuins.Core`, `ShroudedRuins.Data`, `Unity.InputSystem`, `Unity.Cinemachine`
- `ShroudedRuins.View` → `ShroudedRuins.Engine`, `ShroudedRuins.Core`, `ShroudedRuins.Data`, `Unity.TextMeshPro`, `Unity.InputSystem`, `UnityEngine.UI`
- `ShroudedRuins.Engine.Editor` (`Editor`) → `ShroudedRuins.Engine`, `ShroudedRuins.Core`, `ShroudedRuins.Data`, `Unity.InputSystem`
- `ShroudedRuins.View.Editor` (`Editor`) → `ShroudedRuins.View`, `ShroudedRuins.Engine`, `ShroudedRuins.Core`, `ShroudedRuins.Data`, `Unity.InputSystem`, URP
- `ShroudedRuins.Tests.EditMode` (`Editor`) → `ShroudedRuins.Systems`, `ShroudedRuins.Core`, `ShroudedRuins.Data`, NUnit, TestRunner

---

## 三、 EventBus 事件通訊矩陣（跨層／跨系統修改必查）

修改任何事件結構體或事件處理流程時，請務必同時檢查對應的 **Publisher** 與 **Subscriber**：

| 事件型別 | 定義位置 | 發布者（Publishers） | 訂閱者（Subscribers） |
| :--- | :--- | :--- | :--- |
| `LocomotionStateChangedEvent` | `Core/GameplayIntentsAndEvents.cs` | `Engine/CharacterMotor.cs` | `View/CharacterAnimatorBridge.cs` |
| `CombatStateChangedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `View/CharacterAnimatorBridge.cs`, `View/HudController.cs` |
| `AttackExecutionRequestedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs` |
| `FormationPlacedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs`, `View/SpatialAudioController.cs`, `View/Vfx3DPoolManager.cs` |
| `HitResolvedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Systems/EnemyAiSystem.cs`, `Systems/ProficiencySystem.cs`, `Engine/CombatLoopController.cs`, `View/HudController.cs`, `View/SpatialAudioController.cs`, `View/Vfx3DPoolManager.cs` |
| `EntityHealthChangedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `View/HudController.cs` |
| `EntityDefeatedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs` | `Systems/EnemyAiSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/TribulationSystem.cs` |
| `ProficiencyGainedEvent` | `Core/CombatContracts.cs` | `Systems/ProficiencySystem.cs` | （待接 UI / VFX） |
| `CultivationBreakthroughEvent` | `Core/P3Contracts.cs` | `Systems/CultivationSystem.cs` | `View/HudController.cs` |
| `TribulationStartedEvent` | `Core/P3Contracts.cs` | `Systems/TribulationSystem.cs` | `Engine/TribulationController.cs` |
| `TribulationLightningTelegraphEvent` | `Core/P3Contracts.cs` | `Systems/TribulationSystem.cs` | `Engine/TribulationController.cs`, `View/SpatialAudioController.cs` |
| `TribulationCompletedEvent` | `Core/P3Contracts.cs` | `Systems/TribulationSystem.cs` | `Engine/ProgressionLoopController.cs`, `Engine/TribulationController.cs` |
| `SoulDissipatedEvent` | `Core/P3Contracts.cs` | `Systems/SamsaraSystem.cs` | `Engine/CombatLoopController.cs`, `View/HudController.cs` |
| `OnSamsaraResetEvent` | `Core/P3Contracts.cs` | `Systems/SamsaraSystem.cs` | `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `TechniqueUnsealedEvent` | `Core/P3Contracts.cs` | `Systems/SamsaraSystem.cs` | （待接 UI 提示） |
| `KarmaDialogueOpenedEvent` | `Core/P4Contracts.cs` | `Engine/KarmaNpcInteractable.cs` | `View/HudController.cs` |
| `KarmaChoiceAppliedEvent` | `Core/P4Contracts.cs` | `Systems/KarmaSystem.cs` | （可擴充 HUD 提示） |
| `WorldNodeTravelRequestedEvent` | `Core/P4Contracts.cs` | `Systems/WorldMapSystem.cs`, `Systems/RiverOfTimeSystem.cs` | `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `UiKarmaChoiceRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/WorldSceneStreamer.cs` |
| `UiTravelNodeRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/WorldSceneStreamer.cs` |
| `UiRestartRunRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `Engine/WorldSceneStreamer.cs` |
| `UiSaveGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiQuitGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `GameSavedEvent` | `Core/P4Contracts.cs` | `Engine/ProgressionLoopController.cs` | `View/HudController.cs` |
| `AchievementUnlockedEvent` | `Core/P4Contracts.cs` | `Systems/AchievementSystem.cs` | `View/HudController.cs` |
| `UiStartNewGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiLoadGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiApplySettingsRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `GameLoadedEvent` | `Core/P4Contracts.cs` | `Engine/ProgressionLoopController.cs` | `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `EnterRiverOfTimeRequestEvent` | `Core/RiverOfTimeContracts.cs` | （待 UI / 觸發器發布） | （待串接 `WorldSceneStreamer`） |
| `CompleteRiverCrossingRequestEvent` | `Core/RiverOfTimeContracts.cs` | （待 UI / 觸發器發布） | `Engine/WorldSceneStreamer.cs` |
| `RiverOfTimeStateChangedEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `View/HudController.cs` |
| `RiverOfTimeKarmaAlteredEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `View/HudController.cs` |
| `RiverOfTimeBacklashEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `RiverOfTimeRejectedEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `View/HudController.cs` |

---

## 四、 檔案關聯明細（依層級分類）

所有路徑皆相對於 `Chronicles of the Shrouded Ruins/Assets/_Project/`。

### 1. L1 Data（`ShroudedRuins.Data` & `ShroudedRuins.Data.Editor`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Data/GameEnums.cs` | `EraRealm`, `CultivationPathType`, `BreakthroughMode`, `DamageNature`, `ItemCategory`, `StatType`, `ModifierOp`, `CombatState`, `ConditionType` | 無 | 幾乎所有 `Data`, `Core`, `Systems`, `Engine`, `View`, `Tests` 檔案 |
| `Data/IdentifiableSO.cs` | `IdentifiableSO` | 無 | 所有 `*SO.cs` |
| `Data/CommonDataStructs.cs` | `StatModifier`, `ConditionDefinition` | `Data/GameEnums.cs` | `Data/ConstitutionSO.cs`, `Data/KarmaEventSO.cs`, `Data/OriginSO.cs`, `Data/TechniqueSO.cs`, `Data/TreasureSO.cs`, `Data/WorldNodeSO.cs`, `Core/ConditionEvaluator.cs`, `Core/ModifierPipeline.cs`, `Systems/CharacterSystem.cs`, `Tests/EditMode/ModifierAndConditionTests.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Data/OriginSO.cs` | `ItemStackEntry`, `OriginSO` | `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Systems/CharacterSystem.cs`, `Engine/ProgressionLoopController.cs` |
| `Data/ConstitutionSO.cs` | `ConstitutionSO` | `Data/CommonDataStructs.cs`, `Data/IdentifiableSO.cs` | `Systems/CharacterSystem.cs`, `Engine/ProgressionLoopController.cs` |
| `Data/CultivationPathSO.cs` | `RealmTierConfig`, `CultivationPathSO` | `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Data/CultivationPathCatalog.cs`, `Systems/CultivationSystem.cs`, `Engine/ProgressionLoopController.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Data/CultivationPathCatalog.cs` | `CultivationPathCatalog` | `Data/CultivationPathSO.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `View/HudController.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Data/TechniqueSO.cs` | `TechniqueBaseParams`, `MasteryScalingConfig`, `ChargeConfig`, `ReincarnationAidCondition`, `TechniqueSO` | `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Core/ConditionEvaluator.cs`, `Core/ModifierPipeline.cs`, `Core/TechniqueParamResolver.cs`, `Systems/ActionCombatSystem.cs`, `Systems/SamsaraSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/HitboxDriver.cs`, `Tests/EditMode/*Tests.cs` |
| `Data/TreasureSO.cs` | `TreasureSO` | `Data/CommonDataStructs.cs`, `Data/IdentifiableSO.cs` | `Systems/SamsaraSystem.cs` |
| `Data/ItemSO.cs` | `ItemSO` | `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | （待接 `.asset` 道具庫與背包系統） |
| `Data/EnemySO.cs` | `LootDropEntry`, `EnemySO` | `Data/IdentifiableSO.cs` | （待接 `.asset` 敵人配置與生成系統） |
| `Data/WorldNodeSO.cs` | `WorldNodeSO` | `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Systems/WorldMapSystem.cs`, `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Data/KarmaEventSO.cs` | `KarmaChoice`, `KarmaEventSO` | `Data/CommonDataStructs.cs`, `Data/IdentifiableSO.cs` | `Systems/KarmaSystem.cs`, `Engine/KarmaNpcInteractable.cs`, `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Data/Editor/DefaultGameDataAssetGenerator.cs` | `DefaultGameDataAssetGenerator` | `Data/*SO.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs` | Unity Editor Menu（生成 `Assets/_Project/Data/Assets/**/*.asset`） |

### 2. L2 Core（`ShroudedRuins.Core`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Core/EntityId.cs` | `EntityId` | 無 | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Systems/*`, `Engine/*`, `View/*`, `Tests/*` |
| `Core/EventBus.cs` | `IGameEvent`, `EventBus` | 無 | `Core/*Contracts.cs`, `Systems/*`, `Engine/GameRuntimeContext.cs`, `View/*`, `Tests/*` |
| `Core/GameClock.cs` | `GameClock` | 無 | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs`, `Systems/EnemyAiSystem.cs`, `Systems/RiverOfTimeSystem.cs`, `Systems/TribulationSystem.cs`, `Engine/GameRuntimeContext.cs`, `Tests/*` |
| `Core/GameStateStore.cs` | `IConditionContext`, `LearnedTechniqueState`, `GameStateSnapshot`, `GameStateStore` | `Core/ConditionEvaluator.cs`, `Data/GameEnums.cs` | `Core/ConditionEvaluator.cs`, `Core/SaveSystem.cs`, `Systems/*` (除 `EnemyAiSystem`, `TribulationSystem`), `Engine/GameRuntimeContext.cs`, `Tests/*` |
| `Core/ConditionEvaluator.cs` | `ConditionEvaluator` | `Core/GameStateStore.cs`, `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Core/GameStateStore.cs`, `Systems/KarmaSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/WorldMapSystem.cs`, `Tests/EditMode/ModifierAndConditionTests.cs` |
| `Core/ModifierPipeline.cs` | `ModifierPipeline` | `Core/TechniqueParamResolver.cs`, `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs`, `Tests/EditMode/ModifierAndConditionTests.cs`, `Tests/EditMode/TechniqueParamResolverTests.cs` |
| `Core/TechniqueParamResolver.cs` | `ResolvedTechniqueStats`, `TechniqueParamResolver` | `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Core/CombatContracts.cs`, `Core/ModifierPipeline.cs`, `Systems/ActionCombatSystem.cs`, `Engine/FormationFieldController.cs`, `Engine/HitboxDriver.cs`, `Engine/TribulationController.cs`, `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/TechniqueParamResolverTests.cs` |
| `Core/SaveSystem.cs` | `PathRealmEntry`, `ItemCountEntry`, `NpcAffinityEntry`, `RunSaveData`, `SamsaraSaveData`, `SaveSystem` | `Core/GameStateStore.cs`, `Data/GameEnums.cs` | `Systems/SamsaraSystem.cs`, `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs`, `Tests/EditMode/SaveSystemAndClockTests.cs` |
| `Core/PlayerDatabase.cs` | `PlayerProfileRecord`, `PlayerCombatStatsRecord`, `PlayerCultivationRecord`, `PlayerDatabaseRecord`, `PlayerDatabase` | `Core/GameStateStore.cs`, `Core/SaveSystem.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `View/HudController.cs`, `Tests/EditMode/SaveSystemAndClockTests.cs` |
| `Core/GameplayIntentsAndEvents.cs` | `MoveIntent`, `LookIntent`, `DodgeIntent`, `JumpIntent`, `ToggleFlightIntent`, `LockOnToggleIntent`, `LocomotionStateChangedEvent` | `Core/EventBus.cs` | `Engine/CharacterMotor.cs`, `Engine/CombatLoopController.cs`, `Engine/InputIntentAdapter.cs`, `Engine/ThirdPersonCameraRig.cs`, `View/CharacterAnimatorBridge.cs` |
| `Core/CombatContracts.cs` | `ChargeStartIntent`, `ChargeReleaseIntent`, `PlaceFormationIntent`, `HitReport`, `CombatStateChangedEvent`, `HitResolvedEvent`, `EntityHealthChangedEvent`, `EntityDefeatedEvent`, `FormationPlacedEvent`, `ProficiencyGainedEvent`, `AttackExecutionRequestedEvent` | `Core/EventBus.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs` | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs`, `Systems/EnemyAiSystem.cs`, `Systems/ProficiencySystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/TribulationSystem.cs`, `Engine/*`, `View/*`, `Tests/*` |
| `Core/P3Contracts.cs` | `CultivationBreakthroughEvent`, `TribulationStartedEvent`, `TribulationLightningTelegraphEvent`, `TribulationCompletedEvent`, `SoulDissipatedEvent`, `OnSamsaraResetEvent`, `TechniqueUnsealedEvent` | `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/CultivationSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/TribulationSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `Engine/TribulationController.cs`, `Engine/WorldSceneStreamer.cs`, `View/HudController.cs`, `View/SpatialAudioController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Core/P4Contracts.cs` | `KarmaChoiceAppliedEvent`, `WorldNodeTravelRequestedEvent`, `UiTravelNodeRequestEvent`, `UiKarmaChoiceRequestEvent`, `UiRestartRunRequestEvent`, `KarmaDialogueOpenedEvent` | `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/KarmaSystem.cs`, `Systems/RiverOfTimeSystem.cs`, `Systems/WorldMapSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/KarmaNpcInteractable.cs`, `Engine/ProgressionLoopController.cs`, `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `Core/RiverOfTimeContracts.cs` | `EnterRiverOfTimeRequestEvent`, `CompleteRiverCrossingRequestEvent`, `RiverOfTimeStateChangedEvent`, `RiverOfTimeRejectedEvent`, `RiverOfTimeKarmaAlteredEvent`, `RiverOfTimeBacklashEvent` | `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/RiverOfTimeSystem.cs`, `Engine/WorldSceneStreamer.cs`, `View/HudController.cs`, `Tests/EditMode/RiverOfTimeTests.cs` |

### 3. L3 Systems（`ShroudedRuins.Systems`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Systems/ActionCombatSystem.cs` | `ActionCombatSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/ModifierPipeline.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Engine/CombatLoopController.cs`, `Engine/FormationFieldController.cs`, `Engine/HitboxDriver.cs`, `Engine/TribulationController.cs`, `Tests/EditMode/ActionCombatSystemTests.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/AchievementSystem.cs` | `AchievementSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Core/P4Contracts.cs`, `Core/RiverOfTimeContracts.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Systems/CharacterSystem.cs` | `CharacterSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/ModifierPipeline.cs`, `Data/CommonDataStructs.cs`, `Data/ConstitutionSO.cs`, `Data/GameEnums.cs`, `Data/OriginSO.cs` | `Engine/ProgressionLoopController.cs` |
| `Systems/CultivationSystem.cs` | `CultivationSystem` | `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Data/CultivationPathSO.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/EnemyAiSystem.cs` | `AiBehaviorState`, `EnemyAiSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs` | `Engine/CombatLoopController.cs` |
| `Systems/InventorySystem.cs` | `InventorySystem` | `Core/GameStateStore.cs` | （待接 Engine 拾取與背包控制器） |
| `Systems/KarmaSystem.cs` | `NpcAttitude`, `KarmaSystem` | `Core/ConditionEvaluator.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P4Contracts.cs`, `Data/KarmaEventSO.cs` | `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Systems/ProficiencySystem.cs` | `ProficiencySystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs` | `Engine/CombatLoopController.cs`, `Tests/EditMode/ActionCombatSystemTests.cs` |
| `Systems/RiverOfTimeSystem.cs` | `RiverOfTimeSystem` | `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/P4Contracts.cs`, `Core/RiverOfTimeContracts.cs`, `Data/GameEnums.cs` | `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/RiverOfTimeTests.cs` |
| `Systems/SamsaraSystem.cs` | `SamsaraSystem` | `Core/CombatContracts.cs`, `Core/ConditionEvaluator.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Core/SaveSystem.cs`, `Data/TechniqueSO.cs`, `Data/TreasureSO.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/TribulationSystem.cs` | `TribulationSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/P3Contracts.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/WorldMapSystem.cs` | `WorldMapSystem` | `Core/ConditionEvaluator.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P4Contracts.cs`, `Data/GameEnums.cs`, `Data/WorldNodeSO.cs` | `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |

### 4. L4 Engine（`ShroudedRuins.Engine` & `ShroudedRuins.Engine.Editor`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Engine/GameRuntimeContext.cs` | `GameRuntimeContext` | `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs` | 幾乎所有 `Engine/*` 與 `View/*` 元件 |
| `Engine/EntityActorTag.cs` | `EntityActorTag` | `Engine/GameRuntimeContext.cs` | `Engine/CharacterMotor.cs`, `Engine/CombatLoopController.cs`, `Engine/HitboxDriver.cs`, `Engine/HurtboxTarget.cs`, `Engine/InputIntentAdapter.cs`, `Engine/KarmaNpcInteractable.cs`, `Engine/ProgressionLoopController.cs`, `Engine/ThirdPersonCameraRig.cs`, `Engine/WorldSceneStreamer.cs`, `View/CharacterAnimatorBridge.cs`, `View/HudController.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/HurtboxTarget.cs` | `HurtboxTarget` | `Engine/EntityActorTag.cs` | `Engine/FormationFieldController.cs`, `Engine/HitboxDriver.cs`, `Engine/TribulationController.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/ThirdPersonCameraRig.cs` | `ThirdPersonCameraRig` | `Core/GameplayIntentsAndEvents.cs`, `Engine/EntityActorTag.cs` | `Engine/CharacterMotor.cs`, `Engine/InputIntentAdapter.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/CharacterMotor.cs` | `CharacterMotor` | `Core/GameplayIntentsAndEvents.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/ThirdPersonCameraRig.cs` | `Engine/CombatLoopController.cs`, `Engine/InputIntentAdapter.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/InputIntentAdapter.cs` | `InputIntentAdapter` | `Core/GameplayIntentsAndEvents.cs`, `Engine/CharacterMotor.cs`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs`, `Engine/ThirdPersonCameraRig.cs` | `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/HitboxDriver.cs` | `HitboxDriver` | `Core/CombatContracts.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs`, `Engine/EntityActorTag.cs`, `Engine/HurtboxTarget.cs`, `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/FormationFieldController.cs` | `FormationFieldController` | `Core/CombatContracts.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Engine/GameRuntimeContext.cs`, `Engine/HurtboxTarget.cs`, `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs` |
| `Engine/CombatLoopController.cs` | `CombatLoopController` | `Core/*`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs`, `Engine/CharacterMotor.cs`, `Engine/EntityActorTag.cs`, `Engine/FormationFieldController.cs`, `Engine/GameRuntimeContext.cs`, `Engine/HitboxDriver.cs`, `Systems/ActionCombatSystem.cs`, `Systems/EnemyAiSystem.cs`, `Systems/ProficiencySystem.cs` | `Engine/InputIntentAdapter.cs`, `Engine/ProgressionLoopController.cs`, `Engine/TribulationController.cs`, `Engine/WorldSceneStreamer.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/ProgressionLoopController.cs` | `ProgressionLoopController` | `Core/P3Contracts.cs`, `Core/P4Contracts.cs`, `Core/SaveSystem.cs`, `Data/*`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Systems/CharacterSystem.cs`, `Systems/CultivationSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/TribulationSystem.cs` | `Engine/WorldSceneStreamer.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/TribulationController.cs` | `TribulationController` | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Engine/CombatLoopController.cs`, `Engine/GameRuntimeContext.cs`, `Engine/HurtboxTarget.cs`, `Systems/ActionCombatSystem.cs` | `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/KarmaNpcInteractable.cs` | `KarmaNpcInteractable` | `Core/P4Contracts.cs`, `Data/KarmaEventSO.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/WorldSceneStreamer.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/WorldSceneStreamer.cs` | `WorldSceneStreamer` | `Core/*`, `Data/GameEnums.cs`, `Data/KarmaEventSO.cs`, `Data/WorldNodeSO.cs`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/ProgressionLoopController.cs`, `Systems/KarmaSystem.cs`, `Systems/RiverOfTimeSystem.cs`, `Systems/WorldMapSystem.cs` | `Engine/KarmaNpcInteractable.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/Editor/GrayboxSceneBuilder.cs` | `GrayboxSceneBuilder` | `Engine/*` (P1-P3 測試場景建構) | Unity Editor Menu |
| `Engine/Editor/BuildAndPublishTool.cs` | `BuildAndPublishTool` | `EditorBuildSettings`, `Launcher/Publish-Release.ps1` | Unity Editor Menu / CLI `-executeMethod` |

### 5. L5 View（`ShroudedRuins.View` & `ShroudedRuins.View.Editor`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `View/CharacterAnimatorBridge.cs` | `CharacterAnimatorBridge` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameplayIntentsAndEvents.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/HudController.cs` | `HudController` | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Core/P4Contracts.cs`, `Core/RiverOfTimeContracts.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/SpatialAudioController.cs` | `SpatialAudioController` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/P3Contracts.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/Vfx3DPoolManager.cs` | `Vfx3DPoolManager` | `Core/CombatContracts.cs`, `Data/GameEnums.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/Editor/P4WorldSceneBuilder.cs` | `P4WorldSceneBuilder` | `Data/CultivationPathCatalog.cs`, `Data/CultivationPathSO.cs`, `Data/GameEnums.cs`, `Engine/*`, `View/*` | Unity Editor Menu（建構 `Assets/Scenes/` 與 `Assets/_Project/GeneratedWorld/`） |

### 6. EditMode Tests（`ShroudedRuins.Tests.EditMode`）

| 檔案 | 驗證目標 |
| :--- | :--- |
| `Tests/EditMode/ActionCombatSystemTests.cs` | `ActionCombatSystem`, `ProficiencySystem` |
| `Tests/EditMode/KarmaAndWorldMapTests.cs` | `KarmaSystem`, `WorldMapSystem` |
| `Tests/EditMode/ModifierAndConditionTests.cs` | `ModifierPipeline`, `ConditionEvaluator` |
| `Tests/EditMode/RiverOfTimeTests.cs` | `RiverOfTimeSystem` |
| `Tests/EditMode/SamsaraAndCultivationTests.cs` | `SamsaraSystem`, `CultivationSystem`, `TribulationSystem`, `ActionCombatSystem` |
| `Tests/EditMode/SaveSystemAndClockTests.cs` | `SaveSystem`, `GameClock`, `EventBus` |
| `Tests/EditMode/TechniqueParamResolverTests.cs` | `TechniqueParamResolver`, `ModifierPipeline` |

### 7. 場景與非程式碼資產（Scenes & Assets）

- `Assets/Scenes/Graybox_Test.unity` ← 由 `Engine/Editor/GrayboxSceneBuilder.cs` 與 `View/Editor/P4WorldSceneBuilder.cs` 生成
- `Assets/_Project/Data/Assets/**/*.asset` ← 由 `Data/Editor/DefaultGameDataAssetGenerator.cs` 生成，並由 `P4WorldSceneBuilder.cs` 掛載至 `ProgressionLoopController`、`CombatLoopController`、`WorldSceneStreamer`、`KarmaNpcInteractable`
- `Assets/SourceFiles/InputSystem/InputSystem_Actions.inputactions` ← 由 `Engine/InputIntentAdapter.cs` 與場景建構器掛載
- `Assets/_Project/GeneratedWorld/*.asset` / `*.terrainlayer` / `WorldSkybox.mat` ← 由 `View/Editor/P4WorldSceneBuilder.cs` 生成
- `Assets/_Project/Art/Textures/*/{albedo,normal}.jpg` ← Poly Haven CC0 PBR 貼圖，由 `View/Editor/P4WorldSceneBuilder.cs` 套用至三界地形與石屋材質
- `Assets/_Project/Art/Characters/Player.fbx` ← Mixamo 匯入位置（詳見同目錄 `MIXAMO_IMPORT_GUIDE.md`），存在時由 `P4WorldSceneBuilder.cs` 自動替換玩家模型

### 8. 獨立啟動器與版本對齊（`Launcher/`・獨立於 Unity 編譯）

| 檔案 | 主要型別 / 用途 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Launcher/manifest.json` | 遠端／本地版本與檔案 SHA-256 清單規格 | 無 | `Launcher/LauncherForm.cs`, `Launcher/ManifestComparer.cs` |
| `Launcher/Generate-Manifest.ps1` | 掃描 `Build/` 並計算 SHA-256 生成 `manifest.json` | `Build/` 打包產物 | `Launcher/manifest.json`, `Launcher/Publish-Release.ps1` |
| `Launcher/Publish-Release.ps1` | 呼叫 `Generate-Manifest.ps1` 並透過 `gh` 分批上傳 `Build/` 至 GitHub Release | `Launcher/Generate-Manifest.ps1`, `Build/` | GitHub Releases |
| `.github/workflows/build-and-release.yml` | GitHub Actions（`self-hosted`）自動打包 Unity、生成 `manifest.json` 並發布 Release | `Launcher/Generate-Manifest.ps1`, `BuildAndPublishTool.BuildWindowsCli` | GitHub Releases, `Launcher/manifest.json` |
| `Launcher/launcher.config.json` | 遠端 `manifest.json` URL 與遊戲目錄設定 | 無 | `Launcher/Program.cs` |
| `Launcher/UpdateManifest.cs` | `UpdateManifest`, `ManifestFileEntry`, `LauncherConfig` | 無 | `Launcher/ManifestComparer.cs`, `Launcher/UpdateDownloader.cs`, `Launcher/LauncherForm.cs`, `Launcher/Program.cs` |
| `Launcher/ManifestComparer.cs` | `UpdatePlan`, `ManifestComparer`（SHA-256 比對與閾值判定） | `Launcher/UpdateManifest.cs` | `Launcher/UpdateDownloader.cs`, `Launcher/LauncherForm.cs`, `Launcher/Program.cs` |
| `Launcher/UpdateDownloader.cs` | `UpdateProgress`, `UpdateDownloader`（`.tmp` 下載＋SHA-256 校驗＋原子替換） | `Launcher/ManifestComparer.cs`, `Launcher/UpdateManifest.cs` | `Launcher/LauncherForm.cs` |
| `Launcher/LauncherForm.cs` | `LauncherForm`（進度條視窗＋大更新確認彈窗＋啟動遊戲） | `Launcher/ManifestComparer.cs`, `Launcher/UpdateDownloader.cs`, `Launcher/UpdateManifest.cs` | `Launcher/Program.cs` |
| `Launcher/Program.cs` | `Program`（進入點與 `--self-test` 離線測試） | `Launcher/LauncherForm.cs`, `Launcher/ManifestComparer.cs`, `Launcher/UpdateManifest.cs` | 獨立執行檔 `ShroudedRuins.Launcher.exe` |
