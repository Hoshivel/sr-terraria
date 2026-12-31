# tModLoader 1.4.4 本機編譯與 Steam Workshop 發布指南

本文件說明如何將 `sr-terraria` v1.0.0 的模組原始碼打包成 `.tmod`，進行單人／多人實機測試，並上架至 Steam Workshop。

> **重要提醒**：`.tmod` 的最終編譯以及真實遊戲內的啟動、操作與多人同步測試，必須在已安裝 **Terraria** 與 **tModLoader 1.4.4** 的本機環境完成；CI 與本倉庫的自動化驗證僅涵蓋 `.NET 8 Core` 引擎、單元測試、決定性貼圖、HJSON 四語對齊與原始碼壓縮包檢查。

---

## 1. 準備 `ModSources` 目錄

兩種方式擇一：

### 方式 A：使用發布壓縮包（推薦，解壓即可建置）

1. 從 GitHub Release 或本機執行 `npm run build` 取得 `dist/sr-terraria-1.0.0-modsource.zip`。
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
       ├── Assets/
       │   └── AstralSheet.png
       ├── Common/
       │   ├── Systems/
       │   └── UI/
       ├── Content/
       │   ├── Items/
       │   │   ├── Accessories/
       │   │   └── Placeable/
       │   └── Tiles/
       ├── Core/
       │   ├── AstrolabeBoard.cs
       │   ├── ExpeditionCatalog.cs
       │   ├── ExpeditionEngine.cs
       │   ├── ExpeditionModels.cs
       │   ├── SrLinks.cs
       │   └── TerrariaReactionEngine.cs
       ├── Localization/
       └── LICENSE
   ```
   此時 `SrTerraria.csproj` 內的 `<Import Project="..\tModLoader.targets" />` 會正確指向 `ModSources/tModLoader.targets`，且 `includeSource = true` 會將 `Core/*.cs` 一併封入 `.tmod`。

### 方式 B：從 Git 倉庫手動複製

1. 將本倉庫的 `mod/` 內所有檔案與子目錄複製到 `ModSources/SrTerraria/`。
2. 將 `src/SrTerraria.Core/*.cs` 全部複製到 `ModSources/SrTerraria/Core/`。
3. 移除 `ModSources/SrTerraria/SrTerraria.csproj` 中引用 `..\src\SrTerraria.Core\...` 的 `<ItemGroup>`（讓 SDK 預設直接編譯 `Core/*.cs`）。
4. 確認 `ModSources/tModLoader.targets` 位於上層目錄後即可在 tModLoader 建置。

---

## 2. 在 tModLoader 內編譯 `.tmod`

1. 啟動 **tModLoader 1.4.4**。
2. 前往 **Workshop → Develop Mods**。
3. 找到 **Shattered Realms: Elemental Staves & Astrolabe (`SrTerraria`)**，點擊 **Build + Reload**。
4. 確認無編譯錯誤與在地化鍵警告。

---

## 3. 本機實機驗證清單

### 單人測試
- 進入世界後，聊天欄出現 v1.0.0 快捷鍵與沙盤桌提示（可在客戶端設定切換 `ShowAstrolabeHint`）。
- 合成並放置 3×2 **星盤沙盤桌（`AstralSandboxTableItem`）**：確認桌面上方投射浮動發光的全息 **碎界樹** 與光環，右鍵即可直接開啟自繪 2.5D 碎界星盤；破壞沙盤桌後應正確自動掉落 1 個沙盤桌物品。
- 測試 **自繪 2.5D 碎界星盤（`AstrolabeCanvasElement`）** 三大模式：
  - **模式一《星途破局 1.0》**：5 選 3 英雄草擬 → 10 節點分支「碎界樹」星圖 → 手動 BFS 移動、高地 `+25%` 增傷、英雄終極技、24 張可強化卡牌、12 枚遺物、星辰巨像 Boss，並切換不同泰拉瑞亞生態群系確認右上角生態共振徽章即時更新。
  - **模式二《元素煉金試煉（8 關）》**：實測 8 關評星、撤銷（Undo）與重置（Reset），最高達成 `24/24★`。
  - **模式三《星樞圖鑑與生態導航》**：確認反應／生態圖鑑與白名單 HTTPS 連結二次確認預覽。
- 合成並裝備 **5 件元素飾品遺物**（霜鏡遺物、鳳凰餘燼、界躍羅盤、荊棘冠冕、星界稜鏡），確認屬性加成與法杖共振效果正常，卸下後效果於 `ResetEffects` 正確清除。
- 逐一測試 5 把元素法杖與存檔後臨時地形復原，確認絕不覆蓋寶箱或已放置的星盤沙盤桌。
- 切換 4 種語言（`en-US`、`zh-Hans`、`zh-Hant`、`ja-JP`）檢查無缺字或未解析鍵名。

### 多人測試
- 啟動 tModLoader 專用伺服器（或 Host & Play），確認：
  - 專用伺服器端不觸發任何客戶端 `ModContent.Request`／UI／粒子／音效錯誤。
  - 多人放置與右鍵互動「星盤沙盤桌」時，`TileEntity` 與脈衝特效正確同步。
  - 法杖施法與鳳凰餘燼爆發封包皆受伺服器權威校驗與冷卻保護。

---

## 4. 上架至 Steam Workshop

1. 前往 **Workshop → Develop Mods → Publish**。
2. 確認使用以下素材：
   - 說明文案：`mod/description_workshop.txt`（含 BBCode 格式與 `utm_medium=workshop` 連結）
   - 模組主圖示：`mod/icon.png`（80×80）
   - 縮圖示：`mod/icon_small.png`（30×30）
3. 確認授權聲明清楚（Apache-2.0），不含任何第三方或具版權二進位檔。
4. 先設為 **Unlisted / Friends Only** 完成下載與重載確認後，再公開發布。
