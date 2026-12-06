# 遮天墟紀 | Chronicles of the Shrouded Ruins

> **開發基準文件（Project & Architecture Spec）**
> 本文件定義專案的核心遊戲規格、Unity 防耦合五層架構、系統邊界與開發優先順序，作為後續所有實作與 AI 協作的唯一基準。
>
> **強制修改規範（Pre-Edit Protocol）**：每次修改任何程式碼或資料前，**必須先查閱 [PROJECT_LINKS.md](file:///c:/D/Project/Chronicles%20of%20the%20Shrouded%20Ruins/PROJECT_LINKS.md)**，確認目標檔案的依賴關係、被依賴方與 `EventBus` 事件關聯後再進行修改；若新增或變更關聯，須同步更新 `PROJECT_LINKS.md`。
>
> **強制變更回報規範（Post-Edit Reporting）**：每次對本專案進行任何新增、修改或刪除後，回覆中**必須明確列出**：
> 1. **更改的檔案清單**（含可點擊連結與變更摘要）
> 2. **影響到的部分**（對照 `PROJECT_LINKS.md` 列出受波及的層級／模組、上下游依賴檔案、`EventBus` 發布與訂閱方，以及對應場景或資料資產）

---

## 一、 核心遊戲規格（Game Design & Rules）

### 1. 遊戲類型與引擎
- **引擎**：**Unity**（全專案建立於 Unity 之上）
- **類型**：**3D 第三人稱自由視角即時動作 RPG**
- **嚴格禁止**：**不允許出現任何回合制戰鬥**。

### 2. 世界觀與視覺美學
- **三合一大世界**：融合辰東三部曲紀元交匯——**大荒古域**（《完美世界》）↔ **北斗星域**（《遮天》）↔ **崑崙場域**（《聖墟》）。玩家以「無名陌生人」身份入局，無原著主角光環。
- **三合一視覺介面風格**：
  - **風格一（古卷墨金）**：玄墨黑底、古銅金框、玉簡按鈕、硃砂紅印的史詩古籍質感。
  - **風格二（暗黑系統數值）**：高對比數值面板、三法同修進度條、極境／雜質膠囊標籤、蓄力過載警戒線。
  - **風格三（節點星圖）**：可點擊切換的 3D 星圖傳送介面，直觀呈現大荒 ↔ 北斗 ↔ 崑崙的節點連通與禁區異動。

### 3. 即時動作戰鬥鐵則（Combat Rules）
- **無被動無敵幀（No Passive I-Frames）**：閃避與身法純粹依靠**真實 3D 空間位移**脫離攻擊 Hitbox 範圍，不存在閃避期間自動免疫傷害的機制。
- **無霸體狀態（No Super Armor）**：所有角色與敵人皆無強制無視受擊打斷的霸體狀態。在 `HitReport` 中區分 **`DamageNature`**：
  - `DirectHit`（直接招式／落雷命中）：依正常受擊、硬直或擊退結算（包含蓄力與前搖期間受擊亦會被打斷）。
  - `PeriodicField`（3D 場域陣紋／持續 DOT）：僅結算扣血與減益，**不觸發受擊打斷**，避免角色在領域內無限硬直抽搐。
- **輸入緩衝與取消窗口**：`ActionCombatSystem` 支援短時間輸入緩衝（Input Buffer）與後搖階段（`Recovery`）的純位移閃避取消窗口（Dodge Cancel Window），維持無 I-Frames / 無霸體下的動作流暢度。
- **全攻擊中心距離傷害衰減（Universal Center-Distance Falloff）**：**所有跟攻擊有關的命中判定**（包含普攻、瞬發寶術、蓄力攻擊與過載攻擊），實際傷害皆依**命中點距離該次 Hitbox 中心的距離**進行衰減——**距離碰撞箱中心越遠，受到的傷害越低**。
- **3D 場域陣紋佈置**：玩家可在 3D 戰場地面即時落點佈陣，生成可視化立體結界，對範圍內敵人產生減速、破甲或持續傷害。
- **範圍類視覺半透明鐵則（Semi-Transparent Area Visuals）**：所有範圍類表現（包含保護罩、陣法、天劫預警圈、範圍攻擊特效等）**一律使用半透明材質（URP Transparent）**，禁止不透明遮擋 3D 戰場視線。
- **修為攻防成長與境界輾壓（Realm Scaling & Suppression）**：角色與敵人的攻擊力、防禦力皆隨修為境界提升；雙方境界差距會於傷害結算中產生顯著的「境界輾壓／跨階壓制」倍率。

### 4. `TechniqueSO` 成長與蓄力規則
- **隨修為／熟練度提升而遞減**：
  - 前搖時間（`Windup`）、後搖時間（`Recovery`）、靈力消耗（`QiCost`）、冷卻時間（`Cooldown`）隨修為境界或招式熟練度提升逐步降低（設有最低下限 Floor）。
- **蓄力雙刃劍機制**：
  - 判定窗口（`ActiveWindow`）、Hitbox 尺寸（`HitboxSize`）、靈力消耗（`QiCost`）隨蓄力時間長度增加。
  - **過載懲罰（失去精準瞄準）**：蓄力時間超過設定閾值（`overchargeThreshold`）後，攻擊會**失去精準瞄準點**，改為在與超時幅度對應的一定範圍內隨機偏移的不準確攻擊（並在 HUD 蓄力條標示警戒線）。
  - **碰撞與衰減結算**：只要偏移後的 3D Hitbox 實際碰撞到目標 Hurtbox **依然算作命中**，並套用全攻擊通用的**中心距離傷害衰減**（因偏移導致目標更常落在 Hitbox 邊緣，實際傷害隨之降低）。

### 5. 三法修煉、3D 渡劫與硬核輪迴
- **隨機開局與三法同修**：出身與體質於開局完全隨機，修為從零開始；可同修**亂古法**、**秘境法**、**進化路**。
- **破境因果**：每次突破可選「穩健突破 / 衝擊極境 / 外物強破」，永久影響道基純度、雜質累積與最終戰力上限。
- **3D 實戰渡劫**：突破引動天劫時天空轉暗、雷雲匯聚，玩家須在 3D 空間中實際走位閃避落雷預警圈並扛過所有波次。
- **硬核輪迴規則（Samsara）**：
  - 必須靠機緣習得「輪迴法門」並 **100% 修成**，死亡時才能觸發轉世；未修成前死亡則真靈消散、無繼承結束。
  - **轉世繼承**：保留**體質**、**因果錄**、**隨機 1～3 件法寶**與**所有已學功法／寶術**。
  - **轉世重置與封印**：**出身重新完全隨機**、三法修為歸零；已學功法／寶術中若需要特定輔助（特定境界、體系門檻、法寶、場域陣紋媒介等）才能施展者，轉世後進入**「待條件解封（`SealedByReincarnation`）」**狀態，須重新取得對應條件後方可解除封印使用。

### 6. 高互動因果
- 在 3D 探索中實景遭遇少年石昊、葉凡、楚風或生命禁區存在，抉擇寫入因果錄，動態影響 NPC 敵友態度、交易、切磋或追殺事件。

### 7. 實體雙型小型 AI 模型規範（Entity Dual-AI Model Spec）
- **雙軌強制掛載原則**：每當世界中生成或出現任何新的 **NPC** 或 **野獸（Beast）** 實體時，必須依其身分分類配置對應的「小型專用 AI 模型」，**禁止出現無 AI 的靜態木樁，亦禁止 NPC 與野獸混用同一套 AI 模型**：
  1. **NPC 小型 AI 模型（人族／修士社交與陣營決策型，對應 `NpcFactionAiSystem`）**：
     - 專責處理 NPC 的日常漫遊、護域／護村防禦、對玩家的好感度（Affinity）判定、切磋／敵對轉換、集結支援（Rally）及因果互動前導狀態。
  2. **野獸小型 AI 模型（荒野／凶獸生態與戰鬥型，對應 `EnemyAiSystem`）**：
     - 專責處理野獸／太古凶獸的領地遊蕩（Wander）、仇恨索敵（Aggro）、追擊（Chase）、攻擊冷卻（AttackCooldown）與受擊硬直中斷（Staggered）。
- **純淨隔離與可擴充性**：兩類小型 AI 模型皆須實作於 `ShroudedRuins.Systems`（純 C#、無 `MonoBehaviour`），透過 `EntityId` 綁定實體並經由 `EventBus` 與 `CombatLoopController` 驅動；未來若擴充行為樹、Utility AI 或輕量級本地端推論模型，仍須嚴格維持 **NPC 模型** 與 **野獸模型** 雙軌分離。

### 8. 陣營生態、善惡傾向與合謀摧毀預兆事件規範
- **雙向多元立場（非二元對立）**：
  - **高靈智凶獸友善比例**：具高靈智的太古遺種／凶獸中，須配置一定比例對人類抱持**友善**態度（可和平共處、交易物資或協助抵禦敵對勢力），而非全部預設為無腦紅名怪。
  - **惡意 NPC 比例**：人族／修士 NPC 中亦須配置一定比例對人類（含玩家與聚落）抱持**惡意**的個體或派系（如邪修、叛徒、禁區走狗或劫掠者）。
- **NPC 與野獸合謀摧毀事件**：
  - 惡意 NPC 與野生／敵對凶獸之間有機率達成**合作結盟**，共同策劃並發起對村落、據點或關鍵區域的**摧毀行動**（由 `NpcFactionAiSystem` 與 `EnemyAiSystem` 各自透過 `EventBus` 協同響應，維持同層不直接互 call）。
- **事件預兆與特定人士抵禦任務**：
  - 任何合謀摧毀事件在正式進攻前**必須先產生可感知的預兆**（如特定區域凶獸異常集結、惡意 NPC 密會／異常動向、警戒示警或天象異動）。
  - 預兆觸發後，須由**特定人士**（如村落祭靈、守域長老、鎮守者或關鍵因果 NPC）向玩家**發布抵禦任務**，玩家可於預兆期提前瓦解或於進攻期實際守衛據點，結果寫入因果錄與世界狀態。

### 9. 世界事件連動與因果黑板設計準則（World Event Interconnectivity Spec）
- **黑板解耦原則（不直接互 call）**：全世界的各類動態事件（合謀襲擊、商旅奇遇、獸潮、禁區異動等）之間**嚴禁直接互相引用或硬編碼連鎖呼叫**，一律透過共用的「世界狀態黑板（`GameStateStore` 宏觀指標與因果旗標）」間接連動，維持線性擴充性。
- **讀寫分離機制**：
  - **觸發前（讀取）**：由事件排程／導演層透過 `ConditionEvaluator` 讀取世界指標（如區域繁榮度、邪修活躍度、高靈智凶獸信任度、禁區躁動值）決定事件解鎖條件與發生權重。
  - **結束後（寫入）**：事件結算後僅負責更新 `GameStateStore` 的世界狀態並透過 `EventBus` 廣播變化，供後續其他事件自然響應。
- **防失控煞車規範**：
  - **禁止單幀同步連環觸發**：事件結果只改寫未來事件的權重與前置條件，避免連鎖蝴蝶效應一次破壞世界或任務節奏。
  - **宏觀有感優先**：僅追蹤玩家可感知的關鍵指標（約 10～20 項核心區域／陣營指標與關鍵因果旗標），不追蹤無意義的微觀背景雜訊。
  - **局部模擬與確定性狀態機**：個體 AI（`NpcFactionAiSystem`、`EnemyAiSystem`）保持輕量確定性狀態機並只模擬玩家周邊活動半徑；宏觀調度交由事件層統一發牌，確保可測試性與執行效能。

### 10. 石村 NPC 防區駐守與必要時協防規範（Village Defense Leash & Rescue Spec）
- **平時駐守防區（嚴格邊界 Leash）**：石村友善／中立 NPC（`npc_shiyunfeng`、`npc_shilinhu`、`npc_shihao`、`npc_ermeng`、`npc_shifeijiao` 等）平時**僅駐守於石村防區邊界內**（`VillageDefenseLeashRadius`），玩家在野外自由歷練或戰鬥時**不主動出村出現或跨區追敵**，保持大荒歷練的孤立求生與壓迫感。
- **僅於必要條件出動協防**：石村 NPC 僅在以下四類明確條件成立時，方得出手或短暫越界協助對抗凶獸與惡意 NPC：
  1. **入村威脅**：敵對凶獸或惡意 NPC 闖入石村警戒／防禦半徑（`VillageDefenseAssistRadius` / 柳神結界）。
  2. **合謀攻村**：`ConspiracyAssaultStartedEvent` 觸發正式攻村階段（`WorldEventPhase.ActiveAssault`），石村守備陣容依防線迎敵。
  3. **任務必要**：經由明確護村或出征任務旗標授權協防。
  4. **野外信物召喚救場**：玩家於野外危急時消耗救場信物道具（如「柳神枝葉」`item_liushen_leaf`、「石村骨符」`item_village_bone_talisman`），觸發一次性石村援軍救場（限時協助擊退附近凶獸與惡意 NPC，時限結束或脫戰後自動撤回石村防區）。

---

## 二、 Unity 防耦合五層架構（`.asmdef` 編譯期隔離）

在 `Assets/_Project/` 下透過 Unity Assembly Definition 強制執行**單向依賴**，禁止跨層逆向引用或同層系統互 call：

```text
[ ShroudedRuins.View.asmdef ]       (Animator、3D VFX 物件池、空間音效、古卷墨金 HUD)
        │  只能讀取 State 快照 & 訂閱 EventBus（編譯期禁止直接存取 Systems）
        ▼
[ ShroudedRuins.Engine.asmdef ]     (Cinemachine 自由視角、CharacterController、InputSystem、Hitbox、場景串流)
        │  將物理碰撞與輸入轉為 Intent / HitReport 交給 Systems
        ▼
[ ShroudedRuins.Systems.asmdef ]    (修煉、即時戰鬥、AI、渡劫、輪迴、因果、星圖 — 純 C# 邏輯)
        │  同層模組「禁止互相直接引用」，一律透過 EventBus 通訊
        ▼
[ ShroudedRuins.Core.asmdef ]       (EventBus、StateStore、ModifierPipeline、ConditionEvaluator、TechniqueParamResolver、存檔)
        │
        ▼
[ ShroudedRuins.Data.asmdef ]       (ScriptableObject 靜態配置資產與純 C# 資料結構)
```

### 各層模組詳細職責

1. **`ShroudedRuins.Data`（純資料資產・無邏輯）**
   - 所有 `ScriptableObject` 皆須配置不可變的唯一 `string Id`（禁止依賴 Unity `InstanceID` 存檔）。
   - `OriginSO`、`ConstitutionSO`、`CultivationPathSO`
   - `TechniqueSO`（含 `BaseParams`、`MasteryScalingConfig` 衰減曲線、`ChargeConfig` 與 `overchargeThreshold`／偏移半徑／中心距離傷害衰減曲線、`ReincarnationAidCondition`）
   - `TreasureSO`、`ItemSO`（精血、源石、花粉、陣紋媒介、丹藥）、`WorldNodeSO`、`EnemySO`、`KarmaEventSO`

2. **`ShroudedRuins.Core`（純 C# 核心底座・不依賴場景）**
   - `EntityId`：強型別邏輯實體識別碼，用於連結 `Systems` 與 `Engine` 物理物件。
   - `GameClock`：統一時鐘服務（區分可暫停的 `CombatTime` 與推進壽元的 `WorldLifespan`），禁止各系統直接呼叫 `Time.deltaTime`。
   - `EventBus`：強型別發布／訂閱事件匯流排，切斷同層系統直接耦合。
   - `GameStateStore`：單一真相來源，提供唯讀狀態快照給表現層。
   - `ModifierPipeline`：統一計算體質、極境、道基純度/雜質、法寶與場域的數值加成與減傷。
   - `ConditionEvaluator`：統一評估「待條件解封」與奇遇觸發條件。
   - `TechniqueParamResolver`：無狀態計算器，依 `TechniqueSO` + 當前修為 + 熟練度 + 蓄力時間輸出 `ResolvedTechniqueStats`（前後搖、消耗、冷卻、Hitbox 尺寸、判定窗口、過載旗標、過載偏移半徑與中心距離衰減曲線）。
   - `SaveSystem`：雙層 JSON 存檔分離（`RunSave.json` 當世進度 / `SamsaraSave.json` 輪迴跨世繼承資料與 `SamsaraPending` 斷線保護旗標）。

3. **`ShroudedRuins.Systems`（純 C# 領域系統・無 `MonoBehaviour`）**
   - `CharacterSystem`：開局隨機出身/體質、壽元流逝與屬性聚合。
   - `InventorySystem`：統一管理法寶、消耗品、突破資源、陣紋媒介與 3D 掉落物拾取，供 `ConditionEvaluator` 查詢解封條件。
   - `CultivationSystem`：三法修煉、破境模式結算、道基純度/雜質與輪迴法門掌握度。
   - `ProficiencySystem`：追蹤招式熟練度並發布升級事件。
   - `ActionCombatSystem`：即時狀態機（`Idle` / `Charging` / `Windup` / `Active` / `Recovery` / `Staggered`），含輸入緩衝與後搖閃避取消窗口；處理無 I-Frames / 無霸體的 `DirectHit` 打斷與 `PeriodicField` DOT 分流、對**所有攻擊**依 `HitReport` 回報的「命中點與 Hitbox 中心距離比例」計算中心距離衰減傷害，以及 3D 場域陣紋領域效果。
   - `EnemyAiSystem` & `NpcFactionAiSystem`：貫徹「實體雙型小型 AI 模型規範」——`EnemyAiSystem` 負責野獸與敵對凶獸的遊蕩、索敵、追擊與受擊硬直；`NpcFactionAiSystem` 負責 NPC 的陣營好感、護域防禦、集結支援與切磋／敵對判定。
   - `TribulationSystem`：生成 3D 渡劫落雷座標序列、波次間隔與傷害。
   - `SamsaraSystem`：監聽死亡事件，判定輪迴法門是否 100% 修成，寫入 `SamsaraPending` 並執行轉世繼承過濾與封印標記／解除，同時發布 `OnSamsaraReset` 清理舊世殘留。
   - `KarmaSystem` & `WorldMapSystem`：因果錄、原著 NPC 好感與星圖節點連通控制。

4. **`ShroudedRuins.Engine`（Unity 物理、相機與輸入適配層）**
   - `EntityActorTag`（及 `HurtboxTarget`）：掛載於 3D 角色／怪物上，暴露 `EntityId` 作為物理與邏輯的唯一橋接。
   - `ThirdPersonCameraRig`：封裝 Cinemachine FreeLook / Orbital 自由視角、防穿牆 Collider 與目標鎖定。
   - `CharacterMotor`：基於 `CharacterController` 的相機相對移動、純空間位移閃避、高階御空飛行。
   - `HitboxDriver`：依 `ResolvedTechniqueStats` 動態啟閉 Collider／範圍檢測；若處於蓄力過載，依偏移半徑於目標點周圍產生不準確落點／方向偏移；**所有攻擊**碰撞成立後皆計算「命中點至 Hitbox 中心的距離比例」並連同 `AttackerId`/`TargetId` 與 `DamageNature` 上報 `HitReport`，本身不計算傷害。
   - `InputIntentAdapter`：將 Unity New Input System 轉為 `MoveIntent`、`DodgeIntent`、`ChargeStartIntent`、`ChargeReleaseIntent`、`PlaceFormationIntent`。
   - `WorldSceneStreamer`：管理 Persistent 核心場景與大荒／北斗／崑崙場景的 Additive 非同步載入，並於 `OnSamsaraReset` 時重置場景與實體。

5. **`ShroudedRuins.View`（3D 表現與 UI 層・只讀不寫）**
   - `CharacterAnimatorBridge`：依動態前後搖與狀態同步 `Animator` BlendTree 與播放速度。
   - `Vfx3DPoolManager`：物件池管理十凶寶術特效、過載閃爍、地面陣紋與天劫雷雲／地面預警圈。
   - `SpatialAudioController`：訂閱 `EventBus` 播放 3D 空間音效。
   - `HudController`：古卷墨金美學＋數值膠囊＋蓄力過載警戒條＋可點擊 3D 星圖面板＋`[待條件解封]` 提示。

---

## 三、 遊戲運行流程（Runtime Gameplay Loop）

```text
[ 開局命盤 ]
  └─ 隨機抽取「出身」＋「體質」→ 初始化道體數值與出生紀元（修為歸零）
        │
        ▼
[ 3D 自由探索（大荒古域 ↔ 北斗星域 ↔ 崑崙場域）]
  ├─ 第三人稱自由視角移動／御空／透過可點擊 3D 星圖跨紀元傳送
  ├─ 即時 3D 動作戰鬥（無回合制、無被動無敵幀、無霸體）：
  │     InputIntentAdapter → ActionCombatSystem（Idle / Charging / Windup / Active / Recovery / Staggered）
  │     ├─ 蓄力：放大 Hitbox 與判定窗口（超過閾值失去精準瞄準改為範圍偏移，且距中心越遠傷害越低；蓄力或出招受擊直接打斷）
  │     ├─ 閃避：純 3D 空間位移脫離 Hitbox
  │     └─ 場域：地面即時佈陣產生領域減益／傷害
  ├─ 三法修煉（亂古／秘境／進化）＋ 累積招式熟練度（逐步降低前後搖／耗藍／冷卻）
  └─ 原著 NPC／禁區實景互動 → 寫入因果錄 → ConditionEvaluator 檢查奇遇或功法解封
        │
        ▼
[ 境界圓滿 → 3D 實戰渡劫突破 ]
  └─ 選擇「穩健 / 衝擊極境 / 外物強破」→ 永久改寫道基純度與雜質
  └─ 天劫降臨：於 3D 空間走位躲避落雷預警圈並扛過所有波次 → 破境成功
        │
        ▼（若於戰鬥或渡劫中死亡）
[ 硬核輪迴結算（SamsaraSystem）]
  ├─ 輪迴法門 < 100% ──▶ 真靈消散（無繼承結束）
  └─ 輪迴法門 = 100% ──▶ 觸發轉世：
        ├─ 保留：體質、因果錄、全功法（需輔助者標為「待條件解封」）、隨機 1～3 件法寶
        └─ 重置：出身完全隨機、三法修為歸零 → 回到 [ 開局命盤 ] 開啟下一世
```

---

## 四、 開發實作優先順序（P0 → P4）

1. **P0｜專案骨架與純邏輯底座**
   - 建立 Unity 專案目錄與 5 個 `.asmdef` 編譯隔離。
   - 實作 `L1 Data`（`ScriptableObject` 定義）與 `L2 Core`（`EventBus`、`StateStore`、`ModifierPipeline`、`ConditionEvaluator`、`TechniqueParamResolver`、`SaveSystem`）。
   - 撰寫 Unity Test Runner（EditMode）單元測試驗證數值曲線、蓄力過載與輪迴封印/解封邏輯。
2. **P1｜第三人稱自由視角與運動控制器**
   - 於 3D 灰盒（Graybox）測試場完成 `ThirdPersonCameraRig`（自由旋轉＋防穿牆）與 `CharacterMotor`（相機相對移動、純空間位移閃避、御空）。
3. **P2｜即時動作戰鬥與蓄力／場域系統**
   - 實作 `ActionCombatSystem`、`ProficiencySystem`、`HitboxDriver`、`EnemyAiSystem` 與地面陣紋佈置，打磨無霸體、無 I-Frames、蓄力過載偏移與邊緣傷害衰減的實戰手感。
4. **P3｜三法修煉、3D 渡劫與硬核輪迴**
   - 串接三法突破、3D 落雷躲避實戰試煉，以及轉世繼承與「待條件解封」完整閉環。
5. **P4｜三大紀元 3D 場景、原著 NPC 與視聽整合**
   - 替換灰盒為大荒／北斗／崑崙 3D 場景與星圖傳送介面、實裝石昊／葉凡／楚風互動、古卷墨金 HUD、粒子特效與空間音效。
