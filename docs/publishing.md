# tModLoader 1.4.4 本機編譯與 Steam Workshop 發布指南

本文件說明如何將 `sr-terraria` 的模組原始碼打包成 `.tmod`，進行單人／多人測試，並上架至 Steam Workshop。

> **重要提醒**：`.tmod` 的最終編譯以及真實遊戲內的啟動、操作與多人同步測試，必須在已安裝 **Terraria** 與 **tModLoader 1.4.4** 的本機環境完成；CI 與本倉庫的自動化驗證僅涵蓋 `.NET 8 Core` 引擎、單元測試、決定性貼圖、HJSON 四語對齊與原始碼壓縮包檢查。

---

## 1. 準備 `ModSources` 目錄

兩種方式擇一：

### 方式 A：使用發布壓縮包（推薦，解壓即可建置）

1. 從 GitHub Release 或本機執行 `node scripts/verify-mod.mjs` 取得 `dist/sr-terraria-0.1.0-modsource.zip`。
2. 找到 tModLoader 的 `ModSources` 目錄：
   - Windows：`%USERPROFILE%\Documents\My Games\Terraria\tModLoader\ModSources\`
   - Linux：`~/.local/share/Terraria/tModLoader/ModSources/`
   - macOS：`~/Library/Application Support/Terraria/tModLoader/ModSources/`
3. 在 `ModSources` 下建立 `SrTerraria/`，將壓縮包內容直接解壓至 `ModSources/SrTerraria/`，結構如下：
   ```text
   ModSources/
   ├── tModLoader.targets         # 由 tModLoader 本身提供
   └── SrTerraria/
       ├── SrTerraria.csproj      # 已移除外部 ..\src 連結，直接編譯 Core/*.cs
       ├── build.txt
       ├── description.txt
       ├── description_workshop.txt
       ├── icon.png
       ├── icon_small.png
       ├── SrTerraria.cs
       ├── SrTerrariaConfig.cs
       ├── Common/
       ├── Content/
       ├── Core/
       │   ├── AstrolabeBoard.cs
       │   ├── TerrariaReactionEngine.cs
       │   └── SrLinks.cs
       ├── Localization/
       └── LICENSE
   ```
   此時 `SrTerraria.csproj` 內的 `<Import Project="..\tModLoader.targets" />` 會正確指向 `ModSources/tModLoader.targets`，且 `includeSource = true` 會將 `Core/*.cs` 一併封入 `.tmod`。

### 方式 B：從 Git 倉庫手動複製

1. 將本倉庫的 `mod/` 內所有檔案與子目錄複製到 `ModSources/SrTerraria/`。
2. 將 `src/SrTerraria.Core/{AstrolabeBoard,TerrariaReactionEngine,SrLinks}.cs` 複製到 `ModSources/SrTerraria/Core/`。
3. 移除 `ModSources/SrTerraria/SrTerraria.csproj` 中引用 `..\src\SrTerraria.Core\...` 的 `<ItemGroup>`（讓 SDK 預設直接編譯 `Core/*.cs`）。
4. 確認 `ModSources/tModLoader.targets` 位於上層目錄後即可在 tModLoader 建置。

---

## 2. 在 tModLoader 內編譯 `.tmod`

1. 啟動 **tModLoader 1.4.4**。
2. 前往 **Workshop → Develop Mods**。
3. 找到 **Shattered Realms: Elemental Staves (`SrTerraria`)**，點擊 **Build + Reload**。
4. 確認無編譯錯誤與在地化鍵警告。

---

## 3. 本機實機驗證清單

### 單人測試
- 進入世界後，聊天欄出現 `K` 鍵提示（可在模組設定切換 `ShowAstrolabeHint`）。
- 合成並裝備 `Shattered Astrolabe` 或按 `K`，確認三頁介面（星盤、圖鑑、關於 & 導航）可正常切換，滑鼠點擊不會誤揮武器。
- 實測 6 道解謎關卡、無盡波次與 3 選 1 遺物草案。
- 在「關於 & 導航」點擊連結，確認先顯示網址預覽並經過二次確認才開啟瀏覽器。
- 逐一測試 5 把法杖：
  - `FlameRuneStaff`：野火蔓延圈數上限、蒸發水流、融化冰雪、引爆中毒目標。
  - `FrostRuneStaff`：凍結 3×3 水面成冰橋、熄滅火把、寒霜碎裂額外傷害。
  - `WallRuneStaff`：臨時 3 格高石磚牆，確認到期後復原原地形且不覆蓋箱子／工作台。
  - `VineRuneStaff`：減速中毒，配合烈焰法杖觸發引爆。
  - `RiftRuneStaff`：方向性震退、撞牆暈眩與額外傷害。
- 放置臨時牆體或冰橋後立即**存檔離開再重進**，確認計時復原依然生效。
- 切換 4 種語言（`en-US`、`zh-Hans`、`zh-Hant`、`ja-JP`）檢查無缺字或未解析鍵名。

### 多人測試
- 啟動 tModLoader 專用伺服器（或 Host & Play），確認 `NetmodeID.Server` 正常同步方塊變更與復原，專用伺服器端不觸發任何客戶端 UI／音效／粒子錯誤。

---

## 4. 上架至 Steam Workshop

1. 前往 **Workshop → Develop Mods → Publish**。
2. 確認使用以下素材：
   - 說明文案：`mod/description_workshop.txt`（含 BBCode 格式與 `utm_medium=workshop` 連結）
   - 模組主圖示：`mod/icon.png`（80×80）
   - 縮圖示：`mod/icon_small.png`（30×30）
3. 確認授權聲明清楚（Apache-2.0），不含任何第三方或具版權二進位檔。
4. 先設為 **Unlisted / Friends Only** 完成下載與重載確認後，再公開發布。
