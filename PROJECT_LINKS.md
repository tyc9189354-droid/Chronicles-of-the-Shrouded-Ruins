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
| **Systems 同層隔離** | ✅ 完整 | 13 個 System 之間 **0 直接程式碼引用**（`EnemyAiSystem.cs` 僅於註解提及 `ActionCombatSystem`），完全透過 `EventBus` 與 `GameStateStore` 通訊。 |
| **Core / Systems 純 C#** | ✅ 完整 | 無 `MonoBehaviour`、`Time.deltaTime`、`SceneManager`、`GameObject` 依賴。 |
| **View 只讀隔離** | ✅ 完整 | 僅讀取 `GameStateStore.Snapshot`（含 `PlayerDatabase`）與訂閱 `EventBus`，UI 操作透過 `Ui*RequestEvent` 送回 `Engine`。 |
| **Data Schema 模組化** | ✅ 完整 | 9 種 `ScriptableObject` 皆繼承 `IdentifiableSO`（不可變 `string Id`）。 |
| **Data `.asset` 資產化** | ✅ 已完成 | 已於 `Assets/_Project/Data/Assets/` 建立 `CultivationPaths`、`Origins`、`Constitutions`、`Techniques`、`Treasures`、`Items`、`Enemies`、`WorldNodes`、`KarmaEvents` 等實體 `.asset` 資產，並由 `DefaultGameDataAssetGenerator.cs` 管理；`Engine` 控制器優先讀取序列化 `.asset` 資產，僅於未指派時保留 Fallback。（註：`Data/Assets/` 根目錄尚有舊版 `CultivationPath_*.asset` 重複檔可清理；`WildBeastSpawner.cs` 與 `EnemySO` 亦可進一步串接。） |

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

| 事件型別 | 定義位置 | 發布者（Publishers） | 訂閱者（Subscribers） |
| :--- | :--- | :--- | :--- |
| `LocomotionStateChangedEvent` | `Core/GameplayIntentsAndEvents.cs` | `Engine/CharacterMotor.cs` | `Engine/ProgressionLoopController.cs`, `View/CharacterAnimatorBridge.cs` |
| `CombatStateChangedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Engine/ProgressionLoopController.cs`, `View/CharacterAnimatorBridge.cs`, `View/HudController.cs` |
| `AttackExecutionRequestedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs` |
| `FormationPlacedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs`, `View/SpatialAudioController.cs`, `View/Vfx3DPoolManager.cs` |
| `HitResolvedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `Systems/ProficiencySystem.cs`, `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `View/HudController.cs`, `View/SpatialAudioController.cs`, `View/Vfx3DPoolManager.cs` |
| `EntityHealthChangedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `View/EnemyOverheadTag.cs`, `View/HudController.cs` |
| `EntityDefeatedEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs` | `Systems/AchievementSystem.cs`, `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/TribulationSystem.cs`, `Engine/ProgressionLoopController.cs`, `View/EnemyOverheadTag.cs`, `View/WildBeastSpawner.cs` |
| `NpcCriticallyInjuredEvent` | `Core/CombatContracts.cs` | `Systems/ActionCombatSystem.cs` | `Systems/NpcFactionAiSystem.cs`, `Engine/VillageNpcWanderController.cs`, `View/EnemyOverheadTag.cs` |
| `NpcHealingCompletedEvent` | `Core/CombatContracts.cs` | `Systems/NpcFactionAiSystem.cs` | `Engine/VillageNpcWanderController.cs`, `View/EnemyOverheadTag.cs` |
| `ProficiencyGainedEvent` | `Core/CombatContracts.cs` | `Systems/ProficiencySystem.cs` | （待接 UI / VFX） |
| `CultivationBreakthroughEvent` | `Core/P3Contracts.cs` | `Systems/CultivationSystem.cs` | `Systems/AchievementSystem.cs`, `Engine/ProgressionLoopController.cs`, `View/HudController.cs` |
| `MeditationStateChangedEvent` | `Core/P3Contracts.cs` | `Systems/CultivationSystem.cs` | `View/HudController.cs` |
| `MeditationInterruptedEvent` | `Core/P3Contracts.cs` | `Systems/CultivationSystem.cs` | `View/HudController.cs` |
| `MeditationCompletedEvent` | `Core/P3Contracts.cs` | `Systems/CultivationSystem.cs` | `View/HudController.cs` |
| `CombatCultivationGainedEvent` | `Core/P3Contracts.cs` | `Systems/CultivationSystem.cs` | `View/HudController.cs` |
| `FlightRejectedEvent` | `Core/P3Contracts.cs` | `Engine/CharacterMotor.cs` | `View/HudController.cs` |
| `ActorRealmChangedEvent` | `Core/P3Contracts.cs` | `Engine/CombatLoopController.cs` | `View/EnemyOverheadTag.cs` |
| `TribulationStartedEvent` | `Core/P3Contracts.cs` | `Systems/TribulationSystem.cs` | `Engine/TribulationController.cs` |
| `TribulationLightningTelegraphEvent` | `Core/P3Contracts.cs` | `Systems/TribulationSystem.cs` | `Engine/TribulationController.cs`, `View/SpatialAudioController.cs` |
| `TribulationCompletedEvent` | `Core/P3Contracts.cs` | `Systems/TribulationSystem.cs` | `Engine/ProgressionLoopController.cs`, `Engine/TribulationController.cs` |
| `SoulDissipatedEvent` | `Core/P3Contracts.cs` | `Systems/SamsaraSystem.cs` | `Engine/CombatLoopController.cs`, `View/HudController.cs` |
| `OnSamsaraResetEvent` | `Core/P3Contracts.cs` | `Systems/SamsaraSystem.cs` | `Systems/AchievementSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `TechniqueUnsealedEvent` | `Core/P3Contracts.cs` | `Systems/SamsaraSystem.cs` | （待接 UI 提示） |
| `KarmaDialogueOpenedEvent` | `Core/P4Contracts.cs` | `Engine/KarmaNpcInteractable.cs` | `View/HudController.cs` |
| `KarmaChoiceAppliedEvent` | `Core/P4Contracts.cs` | `Systems/KarmaSystem.cs` | `Systems/AchievementSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs` |
| `WorldNodeTravelRequestedEvent` | `Core/P4Contracts.cs` | `Systems/WorldMapSystem.cs`, `Systems/RiverOfTimeSystem.cs` | `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `AchievementUnlockedEvent` | `Core/P4Contracts.cs` | `Systems/AchievementSystem.cs` | `Engine/ProgressionLoopController.cs`, `View/HudController.cs` |
| `GameLoadedEvent` | `Core/P4Contracts.cs` | `Engine/ProgressionLoopController.cs` | `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `GameSavedEvent` | `Core/P4Contracts.cs` | `Engine/ProgressionLoopController.cs` | `View/HudController.cs` |
| `UiKarmaChoiceRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/WorldSceneStreamer.cs` |
| `UiTravelNodeRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/WorldSceneStreamer.cs` |
| `UiRestartRunRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `Engine/WorldSceneStreamer.cs` |
| `UiSaveGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiLoadGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiStartNewGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiQuitGameRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `UiApplySettingsRequestEvent` | `Core/P4Contracts.cs` | `View/HudController.cs` | `Engine/ProgressionLoopController.cs` |
| `EnterRiverOfTimeRequestEvent` | `Core/RiverOfTimeContracts.cs` | （待 UI / 觸發器發布） | （待串接 `WorldSceneStreamer`） |
| `CompleteRiverCrossingRequestEvent` | `Core/RiverOfTimeContracts.cs` | （待 UI / 觸發器發布） | `Engine/WorldSceneStreamer.cs` |
| `RiverOfTimeStateChangedEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `View/HudController.cs` |
| `RiverOfTimeKarmaAlteredEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `Systems/AchievementSystem.cs`, `View/HudController.cs` |
| `RiverOfTimeBacklashEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `Engine/WorldSceneStreamer.cs`, `View/HudController.cs` |
| `RiverOfTimeRejectedEvent` | `Core/RiverOfTimeContracts.cs` | `Systems/RiverOfTimeSystem.cs` | `View/HudController.cs` |
| `WorldMetricChangedEvent` | `Core/WorldEcologyContracts.cs` | `Systems/EnemyAiSystem.cs`, `Systems/WorldEventDirectorSystem.cs` | （供黑板與 UI 監聽） |
| `ConspiracyOmenTriggeredEvent` | `Core/WorldEcologyContracts.cs` | `Systems/WorldEventDirectorSystem.cs` | `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `View/HudController.cs` |
| `DefenseQuestIssuedEvent` | `Core/WorldEcologyContracts.cs` | `Systems/NpcFactionAiSystem.cs` | `View/HudController.cs` |
| `ConspiracyAssaultStartedEvent` | `Core/WorldEcologyContracts.cs` | `Systems/WorldEventDirectorSystem.cs` | `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `View/HudController.cs` |
| `ConspiracyResolvedEvent` | `Core/WorldEcologyContracts.cs` | `Systems/WorldEventDirectorSystem.cs` | `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `View/HudController.cs` |
| `FriendlyBeastInteractionEvent` | `Core/WorldEcologyContracts.cs` | `Systems/EnemyAiSystem.cs` | `View/HudController.cs` |
| `UiUseRescueTalismanRequestEvent` | `Core/WorldEcologyContracts.cs` | `View/HudController.cs` | `Engine/CombatLoopController.cs` |
| `VillageRescueSummonedEvent` | `Core/WorldEcologyContracts.cs` | `Systems/NpcFactionAiSystem.cs` | `View/HudController.cs` |
| `VillageRescueEndedEvent` | `Core/WorldEcologyContracts.cs` | `Systems/NpcFactionAiSystem.cs` | `View/HudController.cs` |

---

## 四、 檔案關聯明細（依層級分類）

所有路徑皆相對於 `Chronicles of the Shrouded Ruins/Assets/_Project/`。

### 1. L1 Data（`ShroudedRuins.Data` & `ShroudedRuins.Data.Editor`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Data/GameEnums.cs` | `EraRealm`, `CultivationPathType`, `BreakthroughMode`, `DamageNature`, `ItemCategory`, `StatType`, `ModifierOp`, `CombatState`, `ConditionType`, `DispositionAlignment`, `BeastIntelligenceTier`, `WorldEventPhase`, `WorldMetricType` | 無 | 幾乎所有 `Data`, `Core`, `Systems`, `Engine`, `View`, `Tests` 檔案 |
| `Data/IdentifiableSO.cs` | `IdentifiableSO` | 無 | 所有 `*SO.cs` |
| `Data/CommonDataStructs.cs` | `StatModifier`, `ConditionDefinition` | `Data/GameEnums.cs` | `Data/*SO.cs`, `Core/ConditionEvaluator.cs`, `Core/ModifierPipeline.cs`, `Systems/CharacterSystem.cs`, `Tests/*` |
| `Data/OriginSO.cs` | `ItemStackEntry`, `OriginSO` | `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Systems/CharacterSystem.cs`, `Engine/ProgressionLoopController.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Data/Editor/DefaultGameDataAssetGenerator.cs` |
| `Data/ConstitutionSO.cs` | `ConstitutionSO` | `Data/CommonDataStructs.cs`, `Data/IdentifiableSO.cs` | `Systems/CharacterSystem.cs`, `Engine/ProgressionLoopController.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Data/Editor/DefaultGameDataAssetGenerator.cs` |
| `Data/CultivationPathSO.cs` | `RealmTierConfig`, `CultivationPathSO` | `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Data/CultivationPathCatalog.cs`, `Systems/CultivationSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Data/CultivationPathCatalog.cs` | `CultivationPathCatalog` | `Data/CultivationPathSO.cs`, `Data/GameEnums.cs` | `Core/PlayerDatabase.cs`, `Engine/CombatLoopController.cs`, `Engine/ProgressionLoopController.cs`, `View/EnemyOverheadTag.cs`, `View/HudController.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Data/Editor/DefaultGameDataAssetGenerator.cs` |
| `Data/TechniqueSO.cs` | `TechniqueBaseParams`, `MasteryScalingConfig`, `ChargeConfig`, `ReincarnationAidCondition`, `TechniqueSO` | `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Core/ConditionEvaluator.cs`, `Core/ModifierPipeline.cs`, `Core/TechniqueParamResolver.cs`, `Systems/ActionCombatSystem.cs`, `Systems/SamsaraSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/HitboxDriver.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Tests/*` |
| `Data/TreasureSO.cs` | `TreasureSO` | `Data/CommonDataStructs.cs`, `Data/IdentifiableSO.cs` | `Systems/SamsaraSystem.cs`, `Data/Editor/DefaultGameDataAssetGenerator.cs` |
| `Data/ItemSO.cs` | `ItemSO` | `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Data/Editor/DefaultGameDataAssetGenerator.cs`（待接背包與掉落物系統） |
| `Data/EnemySO.cs` | `LootDropEntry`, `EnemySO` | `Data/IdentifiableSO.cs` | `Data/Editor/DefaultGameDataAssetGenerator.cs`（待接 `WildBeastSpawner`） |
| `Data/WorldNodeSO.cs` | `WorldNodeSO` | `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/IdentifiableSO.cs` | `Systems/WorldMapSystem.cs`, `Engine/WorldSceneStreamer.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Data/KarmaEventSO.cs` | `KarmaChoice`, `KarmaEventSO` | `Data/CommonDataStructs.cs`, `Data/IdentifiableSO.cs` | `Systems/KarmaSystem.cs`, `Engine/KarmaNpcInteractable.cs`, `Engine/WorldSceneStreamer.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Data/NpcTradeCatalog.cs` | `TradeItemCategory`, `NpcTradeOffer`, `NpcTradeCatalog` | `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `View/HudController.cs` |
| `Data/Editor/DefaultGameDataAssetGenerator.cs` | `DefaultGameDataAssetGenerator` | `Data/*SO.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs` | Unity Editor Menu（生成 `Assets/_Project/Data/Assets/**/*.asset`） |

### 2. L2 Core（`ShroudedRuins.Core`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Core/EntityId.cs` | `EntityId` | 無 | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Systems/*`, `Engine/*`, `View/*`, `Tests/*` |
| `Core/EventBus.cs` | `IGameEvent`, `EventBus` | 無 | `Core/*Contracts.cs`, `Systems/*`, `Engine/GameRuntimeContext.cs`, `View/*`, `Tests/*` |
| `Core/GameClock.cs` | `GameClock` | 無 | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs`, `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `Systems/RiverOfTimeSystem.cs`, `Systems/TribulationSystem.cs`, `Engine/GameRuntimeContext.cs`, `Tests/*` |
| `Core/GameStateStore.cs` | `IConditionContext`, `LearnedTechniqueState`, `GameStateSnapshot`, `GameStateStore` | `Core/ConditionEvaluator.cs`, `Data/GameEnums.cs` | `Core/ConditionEvaluator.cs`, `Core/PlayerDatabase.cs`, `Core/SaveSystem.cs`, `Systems/*` (除 `EnemyAiSystem`, `TribulationSystem`), `Engine/GameRuntimeContext.cs`, `Tests/*` |
| `Core/ConditionEvaluator.cs` | `ConditionEvaluator` | `Core/GameStateStore.cs`, `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Core/GameStateStore.cs`, `Systems/KarmaSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/WorldMapSystem.cs`, `Tests/EditMode/ModifierAndConditionTests.cs` |
| `Core/ModifierPipeline.cs` | `ModifierPipeline` | `Core/TechniqueParamResolver.cs`, `Data/CommonDataStructs.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Systems/ActionCombatSystem.cs`, `Systems/CharacterSystem.cs`, `Engine/CombatLoopController.cs`, `Tests/EditMode/ActionCombatSystemTests.cs`, `Tests/EditMode/ModifierAndConditionTests.cs`, `Tests/EditMode/TechniqueParamResolverTests.cs` |
| `Core/TechniqueParamResolver.cs` | `ResolvedTechniqueStats`, `TechniqueParamResolver` | `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Core/CombatContracts.cs`, `Core/ModifierPipeline.cs`, `Systems/ActionCombatSystem.cs`, `Engine/CombatLoopController.cs`, `Engine/FormationFieldController.cs`, `Engine/HitboxDriver.cs`, `Engine/TribulationController.cs`, `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/TechniqueParamResolverTests.cs` |
| `Core/SaveSystem.cs` | `PathRealmEntry`, `ItemCountEntry`, `NpcAffinityEntry`, `RunSaveData`, `SamsaraSaveData`, `SaveSystem` | `Core/GameStateStore.cs`, `Data/GameEnums.cs` | `Core/PlayerDatabase.cs`, `Systems/SamsaraSystem.cs`, `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs`, `Tests/EditMode/SaveSystemAndClockTests.cs` |
| `Core/PlayerDatabase.cs` | `PlayerProfileRecord`, `PlayerDatabase` | `Core/GameStateStore.cs`, `Core/SaveSystem.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `View/HudController.cs` |
| `Core/GameplayIntentsAndEvents.cs` | `MoveIntent`, `LookIntent`, `DodgeIntent`, `JumpIntent`, `ToggleFlightIntent`, `LockOnToggleIntent`, `LocomotionStateChangedEvent` | `Core/EventBus.cs` | `Engine/CharacterMotor.cs`, `Engine/CombatLoopController.cs`, `Engine/InputIntentAdapter.cs`, `Engine/ProgressionLoopController.cs`, `Engine/ThirdPersonCameraRig.cs`, `View/CharacterAnimatorBridge.cs` |
| `Core/CombatContracts.cs` | `ChargeStartIntent`, `ChargeReleaseIntent`, `PlaceFormationIntent`, `HitReport`, `CombatStateChangedEvent`, `HitResolvedEvent`, `EntityHealthChangedEvent`, `EntityDefeatedEvent`, `FormationPlacedEvent`, `ProficiencyGainedEvent`, `AttackExecutionRequestedEvent` | `Core/EventBus.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs` | `Systems/*`, `Engine/*`, `View/*`, `Tests/*` |
| `Core/P3Contracts.cs` | `CultivationBreakthroughEvent`, `TribulationStartedEvent`, `TribulationLightningTelegraphEvent`, `TribulationCompletedEvent`, `SoulDissipatedEvent`, `OnSamsaraResetEvent`, `TechniqueUnsealedEvent`, `Meditation*Event`, `FlightRejectedEvent`, `CombatCultivationGainedEvent`, `ActorRealmChangedEvent`, `CultivationManualUnlockedEvent` | `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/*`, `Engine/*`, `View/*`, `Tests/*` |
| `Core/P4Contracts.cs` | `KarmaChoiceAppliedEvent`, `WorldNodeTravelRequestedEvent`, `Ui*RequestEvent`, `KarmaDialogueOpenedEvent`, `GameLoadedEvent`, `GameSavedEvent`, `AchievementUnlockedEvent`, `TradeCompletedEvent`, `WeaponEquippedEvent` | `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/*`, `Engine/*`, `View/CharacterAnimatorBridge.cs`, `View/HudController.cs` |
| `Core/RiverOfTimeContracts.cs` | `EnterRiverOfTimeRequestEvent`, `CompleteRiverCrossingRequestEvent`, `RiverOfTimeStateChangedEvent`, `RiverOfTimeRejectedEvent`, `RiverOfTimeKarmaAlteredEvent`, `RiverOfTimeBacklashEvent` | `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/AchievementSystem.cs`, `Systems/RiverOfTimeSystem.cs`, `Engine/WorldSceneStreamer.cs`, `View/HudController.cs`, `Tests/EditMode/RiverOfTimeTests.cs` |
| `Core/WorldEcologyContracts.cs` | `WorldMetricChangedEvent`, `ConspiracyOmenTriggeredEvent`, `DefenseQuestIssuedEvent`, `ConspiracyAssaultStartedEvent`, `ConspiracyResolvedEvent`, `UiAcceptDefenseQuestRequestEvent`, `FriendlyBeastInteractionEvent`, `UiUseRescueTalismanRequestEvent`, `VillageRescueSummonedEvent`, `VillageRescueEndedEvent` | `Core/EntityId.cs`, `Core/EventBus.cs`, `Data/GameEnums.cs` | `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `Systems/WorldEventDirectorSystem.cs`, `Engine/CombatLoopController.cs`, `View/HudController.cs`, `Tests/EditMode/WorldEcologyAndConspiracyTests.cs`, `Tests/EditMode/NpcFactionAiTests.cs` |

### 3. L3 Systems（`ShroudedRuins.Systems`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Systems/AchievementSystem.cs` | `AchievementSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Core/P4Contracts.cs`, `Core/RiverOfTimeContracts.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs` |
| `Systems/ActionCombatSystem.cs` | `ActionCombatSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/ModifierPipeline.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs` | `Engine/CombatLoopController.cs`, `Engine/FormationFieldController.cs`, `Engine/HitboxDriver.cs`, `Engine/TribulationController.cs`, `Tests/EditMode/*Tests.cs` |
| `Systems/CharacterSystem.cs` | `CharacterSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/ModifierPipeline.cs`, `Data/CommonDataStructs.cs`, `Data/ConstitutionSO.cs`, `Data/GameEnums.cs`, `Data/OriginSO.cs` | `Engine/ProgressionLoopController.cs` |
| `Systems/CultivationSystem.cs` | `CultivationSystem` | `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Data/CultivationPathSO.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/EnemyAiSystem.cs` | `AiBehaviorState`, `EnemyAiSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs` | `Engine/CombatLoopController.cs` |
| `Systems/InventorySystem.cs` | `InventorySystem` | `Core/GameStateStore.cs` | （待接 Engine 拾取與背包控制器） |
| `Systems/KarmaSystem.cs` | `NpcAttitude`, `KarmaSystem` | `Core/ConditionEvaluator.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P4Contracts.cs`, `Data/KarmaEventSO.cs` | `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Systems/NpcFactionAiSystem.cs` | `NpcFactionAiSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs` | `Engine/CombatLoopController.cs`, `Tests/EditMode/NpcFactionAiTests.cs` |
| `Systems/ProficiencySystem.cs` | `ProficiencySystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs` | `Engine/CombatLoopController.cs`, `Tests/EditMode/ActionCombatSystemTests.cs` |
| `Systems/RiverOfTimeSystem.cs` | `RiverOfTimeSystem` | `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/P4Contracts.cs`, `Core/RiverOfTimeContracts.cs`, `Data/GameEnums.cs` | `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/RiverOfTimeTests.cs` |
| `Systems/SamsaraSystem.cs` | `SamsaraSystem` | `Core/CombatContracts.cs`, `Core/ConditionEvaluator.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Core/SaveSystem.cs`, `Data/TechniqueSO.cs`, `Data/TreasureSO.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/TribulationSystem.cs` | `TribulationSystem` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/P3Contracts.cs`, `Data/GameEnums.cs` | `Engine/ProgressionLoopController.cs`, `Tests/EditMode/SamsaraAndCultivationTests.cs` |
| `Systems/WorldMapSystem.cs` | `WorldMapSystem` | `Core/ConditionEvaluator.cs`, `Core/EventBus.cs`, `Core/GameStateStore.cs`, `Core/P4Contracts.cs`, `Data/GameEnums.cs`, `Data/WorldNodeSO.cs` | `Engine/WorldSceneStreamer.cs`, `Tests/EditMode/KarmaAndWorldMapTests.cs` |
| `Systems/WorldEventDirectorSystem.cs` | `WorldEventDirectorSystem` | `Core/ConditionEvaluator.cs`, `Core/EntityId.cs`, `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs`, `Core/WorldEcologyContracts.cs`, `Data/CommonDataStructs.cs`, `Data/GameEnums.cs` | `Engine/CombatLoopController.cs`, `Tests/EditMode/WorldEcologyAndConspiracyTests.cs` |

### 4. L4 Engine（`ShroudedRuins.Engine` & `ShroudedRuins.Engine.Editor`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `Engine/GameRuntimeContext.cs` | `GameRuntimeContext` | `Core/EventBus.cs`, `Core/GameClock.cs`, `Core/GameStateStore.cs` | 幾乎所有 `Engine/*` 與 `View/*` 元件 |
| `Engine/EntityActorTag.cs` | `EntityActorTag` | `Engine/GameRuntimeContext.cs` | `Engine/*`, `View/CharacterAnimatorBridge.cs`, `View/EnemyOverheadTag.cs`, `View/HudController.cs`, `View/WildBeastSpawner.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/EnvironmentalHazardVolume.cs` | `EnvironmentHazardType`, `EnvironmentalHazardVolume` | `Core/CombatContracts.cs`, `Data/GameEnums.cs`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/HurtboxTarget.cs` | `HurtboxTarget` | `Engine/EntityActorTag.cs` | `Engine/FormationFieldController.cs`, `Engine/HitboxDriver.cs`, `Engine/TribulationController.cs`, `View/WildBeastSpawner.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/ThirdPersonCameraRig.cs` | `ThirdPersonCameraRig` | `Core/GameplayIntentsAndEvents.cs`, `Engine/EntityActorTag.cs` | `Engine/CharacterMotor.cs`, `Engine/InputIntentAdapter.cs`, `Engine/ProgressionLoopController.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/CharacterMotor.cs` | `CharacterMotor` | `Core/GameplayIntentsAndEvents.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/ThirdPersonCameraRig.cs` | `Engine/CombatLoopController.cs`, `Engine/InputIntentAdapter.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/InputIntentAdapter.cs` | `InputIntentAdapter` | `Core/GameplayIntentsAndEvents.cs`, `Engine/CharacterMotor.cs`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs`, `Engine/ThirdPersonCameraRig.cs` | `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/HitboxDriver.cs` | `HitboxDriver` | `Core/CombatContracts.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Data/TechniqueSO.cs`, `Engine/EntityActorTag.cs`, `Engine/HurtboxTarget.cs`, `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs`, `View/WildBeastSpawner.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/FormationFieldController.cs` | `FormationFieldController` | `Core/CombatContracts.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Engine/GameRuntimeContext.cs`, `Engine/HurtboxTarget.cs`, `Systems/ActionCombatSystem.cs` | `Engine/CombatLoopController.cs` |
| `Engine/CombatLoopController.cs` | `CombatLoopController` | `Core/*`, `Data/*`, `Engine/*`, `Systems/ActionCombatSystem.cs`, `Systems/EnemyAiSystem.cs`, `Systems/NpcFactionAiSystem.cs`, `Systems/ProficiencySystem.cs` | `Engine/InputIntentAdapter.cs`, `Engine/ProgressionLoopController.cs`, `Engine/TribulationController.cs`, `Engine/WorldSceneStreamer.cs`, `View/WildBeastSpawner.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/ProgressionLoopController.cs` | `ProgressionLoopController` | `Core/*`, `Data/*`, `Engine/*`, `Systems/AchievementSystem.cs`, `Systems/CharacterSystem.cs`, `Systems/CultivationSystem.cs`, `Systems/SamsaraSystem.cs`, `Systems/TribulationSystem.cs` | `Engine/WorldSceneStreamer.cs`, `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/TribulationController.cs` | `TribulationController` | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Core/TechniqueParamResolver.cs`, `Data/GameEnums.cs`, `Engine/CombatLoopController.cs`, `Engine/GameRuntimeContext.cs`, `Engine/HurtboxTarget.cs`, `Systems/ActionCombatSystem.cs` | `Engine/Editor/GrayboxSceneBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/VillageNpcWanderController.cs` | `VillageNpcWanderController` | `Core/GameplayIntentsAndEvents.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/KarmaNpcInteractable.cs` | `KarmaNpcInteractable` | `Core/P4Contracts.cs`, `Data/KarmaEventSO.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/WorldSceneStreamer.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/WorldManualPickup.cs` | `WorldManualPickup` | `Core/GameStateStore.cs`, `Core/P3Contracts.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/WorldSceneStreamer.cs` | `WorldSceneStreamer` | `Core/*`, `Data/GameEnums.cs`, `Data/KarmaEventSO.cs`, `Data/WorldNodeSO.cs`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/ProgressionLoopController.cs`, `Systems/KarmaSystem.cs`, `Systems/RiverOfTimeSystem.cs`, `Systems/WorldMapSystem.cs` | `Engine/KarmaNpcInteractable.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `Engine/Editor/GrayboxSceneBuilder.cs` | `GrayboxSceneBuilder` | `Engine/*` (P1-P3 測試場景建構) | Unity Editor Menu |

### 5. L5 View（`ShroudedRuins.View` & `ShroudedRuins.View.Editor`）

| 檔案 | 主要型別 | 直接依賴（Depends On） | 被誰依賴（Depended By） |
| :--- | :--- | :--- | :--- |
| `View/CharacterAnimationEventRelay.cs` | `CharacterAnimationEventRelay` | 無 | `View/CharacterAnimatorBridge.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `View/CharacterAnimatorBridge.cs` | `CharacterAnimatorBridge` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/GameplayIntentsAndEvents.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `View/CharacterAnimationEventRelay.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/EnemyOverheadTag.cs` | `EnemyOverheadTag` | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/WildBeastSpawner.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `View/EnvironmentSurfaceAnimator.cs` | `EnvironmentSurfaceAnimator` | 無 | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/HudController.cs` | `HudController` | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Core/P4Contracts.cs`, `Core/PlayerDatabase.cs`, `Core/RiverOfTimeContracts.cs`, `Data/CultivationPathCatalog.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/ProceduralActorAnimator.cs` | `ProceduralActorAnimator` | `Core/CombatContracts.cs`, `Core/GameplayIntentsAndEvents.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs` | `View/ProceduralModelFactory.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Assets/Scenes/Graybox_Test.unity` |
| `View/ProceduralModelFactory.cs` | `HumanoidStyle`, `BeastArchetype`, `ProceduralMeshLibrary`, `ProceduralModelFactory`, `RuntimeProceduralVisualBootstrap` | `Core/CombatContracts.cs`, `Core/GameplayIntentsAndEvents.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `View/ProceduralActorAnimator.cs` | `View/Vfx3DPoolManager.cs`, `View/WildBeastSpawner.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `View/SpatialAudioController.cs` | `SpatialAudioController` | `Core/CombatContracts.cs`, `Core/EventBus.cs`, `Core/P3Contracts.cs`, `Engine/GameRuntimeContext.cs` | `View/Editor/P4WorldSceneBuilder.cs` |
| `View/Vfx3DPoolManager.cs` | `Vfx3DPoolManager` | `Core/CombatContracts.cs`, `Core/P3Contracts.cs`, `Data/GameEnums.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `View/ProceduralModelFactory.cs` | `View/Editor/ExternalAssetIntegrator.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `View/WildBeastSpawner.cs` | `WildBeastSpawner` | `Core/CombatContracts.cs`, `Engine/CombatLoopController.cs`, `Engine/EntityActorTag.cs`, `Engine/GameRuntimeContext.cs`, `Engine/HitboxDriver.cs`, `Engine/HurtboxTarget.cs`, `View/CharacterAnimatorBridge.cs`, `View/EnemyOverheadTag.cs`, `View/ProceduralModelFactory.cs` | `View/Editor/ExternalAssetIntegrator.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `View/XianxiaCharacterOutfitBuilder.cs` | `XianxiaHeadgearType`, `XianxiaBackPropType`, `XianxiaOutfitProfile`, `XianxiaCharacterOutfitBuilder` | `View/ProceduralModelFactory.cs` | `View/Editor/ExternalAssetIntegrator.cs`, `View/Editor/P4WorldSceneBuilder.cs` |
| `View/Editor/ExternalAssetIntegrator.cs` | `ExternalModelAutoConfigurator`, `ExternalAssetIntegratorWindow`, `ExternalAssetIntegrator` | `Engine/EntityActorTag.cs`, `View/Vfx3DPoolManager.cs`, `View/WildBeastSpawner.cs`, `View/XianxiaCharacterOutfitBuilder.cs`, `View/Editor/P4WorldSceneBuilder.cs`, `Assets/Starter Assets/**` | `View/Editor/P4WorldSceneBuilder.cs`、Unity Editor Menu |
| `View/Editor/P4WorldSceneBuilder.cs` | `P4WorldSceneBuilder` | `Data/*`, `Engine/*`, `View/*`, `View/XianxiaCharacterOutfitBuilder.cs`, `View/Editor/ExternalAssetIntegrator.cs`, `Assets/All In One - Heightmaps/**`, `Assets/TerrainSampleAssets/**`, `Assets/Ancraite/**`, `Assets/Starter Assets/**` | Unity Editor Menu（建構 `Assets/Scenes/` 與 `Assets/_Project/GeneratedWorld/`） |

### 6. EditMode Tests（`ShroudedRuins.Tests.EditMode`）

| 檔案 | 驗證目標 |
| :--- | :--- |
| `Tests/EditMode/ActionCombatSystemTests.cs` | `ActionCombatSystem`, `ProficiencySystem` |
| `Tests/EditMode/KarmaAndWorldMapTests.cs` | `KarmaSystem`, `WorldMapSystem`, `AchievementSystem` |
| `Tests/EditMode/ModifierAndConditionTests.cs` | `ModifierPipeline`, `ConditionEvaluator` |
| `Tests/EditMode/NpcFactionAiTests.cs` | `NpcFactionAiSystem`, `ActionCombatSystem` |
| `Tests/EditMode/RiverOfTimeTests.cs` | `RiverOfTimeSystem` |
| `Tests/EditMode/SamsaraAndCultivationTests.cs` | `SamsaraSystem`, `CultivationSystem`, `TribulationSystem`, `ActionCombatSystem` |
| `Tests/EditMode/SaveSystemAndClockTests.cs` | `SaveSystem`, `GameClock`, `EventBus` |
| `Tests/EditMode/TechniqueParamResolverTests.cs` | `TechniqueParamResolver`, `ModifierPipeline` |
| `Tests/EditMode/WorldEcologyAndConspiracyTests.cs` | `EnemyAiSystem`, `NpcFactionAiSystem`, `WorldEventDirectorSystem` |

### 7. 場景、美術與非程式碼資產（Scenes, Art & Assets）

- `Assets/Scenes/Graybox_Test.unity` ← 由 `Engine/Editor/GrayboxSceneBuilder.cs` 與 `View/Editor/P4WorldSceneBuilder.cs` 生成
- `Assets/SourceFiles/InputSystem/InputSystem_Actions.inputactions` ← 由 `Engine/InputIntentAdapter.cs` 與場景建構器掛載
- `Assets/_Project/Data/Assets/**/*.asset` ← 由 `Data/Editor/DefaultGameDataAssetGenerator.cs` 生成，並由 `P4WorldSceneBuilder.cs` 掛載至 `ProgressionLoopController`、`CombatLoopController`、`WorldSceneStreamer`、`KarmaNpcInteractable`
- `Assets/_Project/GeneratedWorld/*.asset` / `*.terrainlayer` / `WorldSkybox.mat` ← 由 `View/Editor/P4WorldSceneBuilder.cs` 生成
- `Assets/_Project/Art/Characters/MIXAMO_IMPORT_GUIDE.md` & `Assets/_Project/Art/Textures/**` ← 美術與材質資源
- `Assets/All In One - Heightmaps/**`、`Assets/TerrainSampleAssets/**`、`Assets/Ancraite/**`、`Assets/Starter Assets/**` ← 外部匯入地形高度圖、地表草叢細節、URP 岩石與玩家人形骨架／動畫資源（由 `P4WorldSceneBuilder.cs` 與 `ExternalAssetIntegrator.cs` 整合）
