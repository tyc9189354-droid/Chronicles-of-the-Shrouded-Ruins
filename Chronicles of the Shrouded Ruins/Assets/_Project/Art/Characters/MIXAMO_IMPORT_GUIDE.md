# Mixamo 角色與動作匯入指南（免費 3D 人物）

因 Mixamo（https://www.mixamo.com/）需登入免費 Adobe 帳號才能下載模型，請依以下 3 步匯入即可自動替換遊戲中的玩家模型：

1. 前往 **mixamo.com** 登入後，於 **Characters** 選擇喜歡的角色（推薦武俠／奇幻／古風角色）。
2. 點擊 **Download**，格式選擇 **`FBX for Unity (.fbx)`**（Pose 選 `T-Pose`），將檔案重新命名為 **`Player.fbx`** 並放進：
   `Chronicles of the Shrouded Ruins/Assets/_Project/Art/Characters/Player.fbx`
3. 在 Unity Editor 中點選 `Player.fbx` → Inspector 分頁 **Rig** → `Animation Type` 改為 **`Humanoid`** → 按 **Apply**；接著重新執行 **`ShroudedRuins > Build Full P4 World Scene`**，系統就會自動將玩家模型替換為該 Mixamo 3D 角色（並支援 `CharacterAnimatorBridge` 播放待機／移動／攻擊動畫）。
