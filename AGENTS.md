<!-- hoshivel:agent-rules v1 -> https://github.com/Hoshivel/workspace -->

# AGENTS.md — sr-terraria（公開）

> 共通流程以 [workspace](https://github.com/Hoshivel/workspace) 的 `AGENTS.md`
> 為準；本檔只列本倉庫規則。外部貢獻者不需要 workspace，可略過 §0。

本檔是給人類與自動化開發代理的公開倉庫協作指南。

## 0. 開工前

1. 把 [workspace](https://github.com/Hoshivel/workspace) clone 到本倉庫的相鄰目錄，
   先讀其中的 `focus.md` 與 `AGENTS.md`；取不到就停止並說明。
2. 待辦與日誌寫在那個倉庫，不得在本倉庫另建副本。

## 1. 入場閱讀順序

1. `README.md` — 本倉庫 v1.0.0 定位、三大星盤模式、世界內整合與驗證狀態表。
2. `src/SrTerraria.Core/` — 零相依、確定性的 .NET 8 核心引擎（《星途破局 1.0》5 英雄肉鴿、8 關元素煉金試煉、生態群系共振、安全地形復原、外部連結白名單）。
3. `mod/` — tModLoader 1.4.4 模組原始碼、自繪 SpriteBatch UI 畫布、3×2 星盤沙盤桌、5 件飾品、5 把法杖、4 語在地化與 16 張決定性貼圖（刻意不加入 `SrTerraria.sln`，以維持無 Terraria DLL 的乾淨建置與 CI）。
4. `docs/publishing.md` — 本機 tModLoader 1.4.4 編譯 `.tmod` 與 Steam Workshop 上架流程。

## 2. 驗證

改動後依序執行以下指令，全部通過再提交：

```sh
dotnet build SrTerraria.sln --configuration Release
dotnet test SrTerraria.sln --configuration Release --no-build
npm run assets && npm run build
git diff --check
```

- `SrTerraria.sln` **不得** 加入 `mod/SrTerraria.csproj`。
- `package.json` 必須維持零相依（無 `dependencies`、`devDependencies`、`peerDependencies`）。
- 貼圖必須由 `node scripts/gen-assets.mjs` 決定性產生，且通過 `--check`。
- 展示預覽圖可由 `node scripts/render-previews.mjs` 產生（預設輸出 `dist/previews`，不得寫死本機絕對路徑）。

## 3. 公開倉庫規則

- **本倉庫為公開倉庫**，採 Apache-2.0 授權。不得提交私有拓撲、內網位址、金鑰、權杖、未公開設定、開發機絕對路徑或任何具版權的 Terraria／tModLoader 二進位檔／DLL。
- **核心引擎確定性與 .NET 8 相容性**：`src/SrTerraria.Core/` 不得使用未種子的 `new Random()`、`Math.random`、`DateTime.Now` 或 .NET 9/10 限定 API。
- **tModLoader 1.4.4 API 衛生**：`mod/` 必須嚴格遵守 tModLoader 1.4.4 API（禁用已淘汰 1.3/1.4.3 API、禁用不存在的 `TileObjectData` 成員、所有客戶端資源與渲染皆須 `!Main.dedServ` 防護）。
- **四語完整對齊**：`mod/Localization/{en-US,zh-Hans,zh-Hant,ja-JP}.hjson` 必須保持 100% 鍵值對齊，且覆蓋所有 C# 程式碼、物品、方塊、卡牌與遺物引用的 `Mods.SrTerraria.*` 鍵。
- **文件與註解**：文件以正體中文為主，程式碼註解使用英文。
- **誠實標示驗證狀態**：未在真實 Terraria + tModLoader 1.4.4 客戶端完成編譯與啟動試玩前，不得宣稱已完成實機驗證。
