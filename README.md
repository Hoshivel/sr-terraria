# Shattered Realms (碎界) for Terraria (`sr-terraria`)

[✦ 碎界官網](https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme) · [▶ 網頁免登入試玩](https://demo.sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme) · [✦ Hoshivel](https://hoshivel.com/?utm_source=sr_terraria&utm_medium=readme) · [Minecraft (sr-mc)](https://github.com/Hoshivel/sr-mc) · [2D 微縮版 (sr-mini)](https://github.com/Hoshivel/sr-mini) · [互動桌布 (sr-wallpaper)](https://github.com/Hoshivel/sr-wallpaper)

專為 **Terraria（tModLoader 1.4.4）** 打造的 **v1.0.0** 深度模組：結合 **自繪 SpriteBatch 2.5D 碎界星盤畫布**（`K` 鍵／隨身星盤／右鍵「星盤沙盤桌」）、**《星途破局 1.0》5 英雄戰術肉鴿**、**《元素煉金試煉（8 關，24/24★）》**、**可放置 3×2「星盤沙盤桌」（附浮空全息「碎界樹」投影）**、**5 件可合成元素飾品遺物**、**5 把元素符印法杖**，以及 **即時泰拉瑞亞生態群系共振**與**可存檔復原的安全地形追蹤器**。

> **English Summary:** *Shattered Realms: Elemental Staves & Astrolabe (`sr-terraria` v1.0.0)* upgrades the Terraria / tModLoader 1.4.4 mod with 16 hand-crafted deterministic pixel-art assets (including the `512×256` `AstralSheet.png` atlas), a custom SpriteBatch 2.5D UI canvas (`AstrolabeCanvasElement`), **Starway Breakthrough 1.0** (3-of-5 SR Heroes, BFS manual movement, High-Ground +25%, Hero Ultimates 0–100%, 7 combat statuses, 24 upgradeable cards, 12 relics, 10-node branching Shattered Realms Tree Constellation & Star Colossus Boss, Live Terraria Biome Resonance), **8 Par-scored Alchemy Trials (24/24★, exhaustively DFS-verified for zero sub-par shortcuts)**, the placeable 3×2 **Astral Sandbox Table** with animated floating holographic **Shattered Realms Tree**, and **5 craftable Elemental Accessory Relics**. The deterministic `.NET 8` core library (`SrTerraria.Core`) builds with 0 warnings and passes all xUnit tests with zero Terraria DLL dependencies.

---

## 核心特色（v1.0.0）

- **自繪 SpriteBatch 2.5D 碎界星盤畫布（`AstrolabeCanvasElement` + `AstralSheet.png`）**：
  - 徹底告別原型灰框網格，改以黑曜鑲金天體圖譜畫布與 `512×256` 決定性像素圖集自繪 10 種 2.5D 高低地／元素棋格、5 位英雄與 7 種敵人／Boss 精靈、HP／護盾／終極技條、BFS 移動高亮、懸停預覽、遺物欄與戰術牌托盤。
- **模式一：《星途破局 1.0》5 英雄戰術肉鴿**：
  - 5 選 3 英雄編成：**白棠**（冰霜控制與治療）、**赤焰**（烈焰先鋒，自帶**鳳凰涅槃**復活爆發）、**暗影**（虛空界躍刺客）、**青蘿**（荊棘劇毒遊俠）、**灰燼**（灰霧築壘策士）。
  - 完整戰術系統：手動 BFS 移動、高地 `+25%` 增傷（沙漠生態 `+35%`）、英雄終極技（`0–100%` 充能）、7 種戰鬥狀態（燃燒／寒霜／3 層凍結與碎裂／劇毒／定身／易傷／鳳凰涅槃）、**24 張可強化 (`+`) 戰術牌**、**12 枚遺物**。
  - **10 節點分支「碎界樹」星圖**：涵蓋 `遭遇戰`／`菁英戰`／`奇遇神龕`／`星使商舖`／`遺物庫`／`營火休整`／`星辰巨像 Boss`，並即時同步玩家所在的 **泰拉瑞亞六大生態群系共振**（森林／雪原／叢林／沙漠／腐化猩紅／地獄）。
- **模式二：《元素煉金試煉（8 關，24/24★）》**：
  - 8 道確定性標準步數（Par）評星試煉，支援多步 **撤銷（Undo）** 與 **重置（Reset）**，經 xUnit **無損窮舉 DFS 測試**證明全 8 關**零超前逃課捷徑（Zero Sub-Par Cheese）**。
- **模式三：《星樞圖鑑與生態導航》**：
  - 完整 6 大元素連鎖反應與 6 大泰拉瑞亞生態群系共振速查，並提供官方白名單 HTTPS 連結（`demo.sr.hoshivel.com`、`sr.hoshivel.com`、`hoshivel.com`、`github.com/Hoshivel/sr-terraria` 等）二次確認開啟。
- **泰拉瑞亞世界深度整合**：
  - **可放置 3×2「星盤沙盤桌」**（`AstralSandboxTableTile` + `AstralSandboxTableEntity` + `AstralSandboxTableItem`）：右鍵直接開啟碎界星盤；`PostDraw` 在桌面正上方投射浮動發光的全息 **「碎界樹」** 與星環光暈。
  - **5 件可合成元素飾品遺物**：**霜鏡遺物**（寒霜反擊與免疫）、**鳳凰餘燼**（抗火與低血餘燼爆發）、**界躍羅盤**（移速與防擊退）、**荊棘冠冕**（回血與荊棘）、**星界稜鏡**（魔力與全法杖元素共振）。
  - **5 把元素符印法杖與安全地形復原**：烈焰／寒霜／築牆／荊棘／界躍法杖皆受伺服器權威封包驗證與冷卻守護，`TerrariaReactionEngine` 嚴格保護箱子與多格方塊（含已放置的星盤沙盤桌），並透過 `TagCompound` 存檔持久化。
- **4 語 100% 鍵值對齊**：`en-US`、`zh-Hans`、`zh-Hant`、`ja-JP`。

---

## 專案架構

```text
sr-terraria/
├── SrTerraria.sln                 # 僅含 SrTerraria.Core 與 xUnit 測試（刻意不含 mod/）
├── src/SrTerraria.Core/           # 零相依 .NET 8 確定性核心（星途破局、煉金試煉、生態共振、安全復原、白名單）
├── tests/SrTerraria.Core.Tests/   # xUnit 測試（含 8/8 試煉 24★ 與無損窮舉 DFS 零逃課證明）
├── mod/                           # tModLoader 1.4.4 模組源碼、UI 畫布、3x2 沙盤桌、5 飾品、5 法杖、4 語與 16 張 PNG
├── scripts/
│   ├── gen-assets.mjs             # 零相依決定性像素藝術與 512×256 AstralSheet.png 產生器
│   ├── verify-mod.mjs             # 零相依驗證器、1:1 Core 同步稽核與雙次決定性封裝器
│   └── render-previews.mjs        # 零相依 1280×720 展示預覽圖產生器（預設輸出 dist/previews）
├── docs/publishing.md             # tModLoader 1.4.4 本機編譯與 Steam Workshop 上架指南
└── .github/workflows/             # CI、CodeQL/Gitleaks/Trivy 安全掃描與 Tag Release
```

---

## 驗證與狀態

```sh
dotnet build SrTerraria.sln --configuration Release
dotnet test SrTerraria.sln --configuration Release --no-build
npm run assets && npm run build
node scripts/render-previews.mjs
```

| 項目 | 狀態 | 說明 |
| --- | --- | --- |
| `.NET 8 Core` 建置與 xUnit 測試 | 已通過 | `SrTerraria.sln` 零警告編譯；涵蓋星途破局 1.0、8 關試煉 `24/24★` 與無損 DFS 零逃課證明、生態共振、安全復原、連結白名單 |
| 決定性像素貼圖（16 張） | 已通過 | `node scripts/gen-assets.mjs --check` 逐位元組一致（含 `512×256` `AstralSheet.png` 與 `54×36` `AstralSandboxTableTile.png`） |
| 四語 HJSON、1:1 Core 同步與安全衛生掃描 | 已通過 | 4 語 100% 鍵值對齊（202 鍵），覆蓋全部物品／方塊／試煉／卡牌／遺物；無過時 1.3/1.4.3 API、無私有拓撲或路徑洩漏 |
| 原始碼壓縮包雙次決定性封裝 | 已通過 | `dist/sr-terraria-1.0.0-modsource.zip` + `SHA256SUMS.txt` |
| tModLoader 1.4.4 `.tmod` 編譯與實機試玩 | 待驗證 | 需於本機 Terraria + tModLoader 1.4.4 環境執行，步驟見 [`docs/publishing.md`](./docs/publishing.md) |

---

## 碎界衍生生態導航

| 倉庫 | 定位與連結 |
| --- | --- |
| `sr-demo` | 瀏覽器免登入試玩離線戰術 Demo（<https://demo.sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme> · <https://github.com/Hoshivel/sr-demo>） |
| `sr-mini` | 2D 微縮版輕量戰術體驗（<https://github.com/Hoshivel/sr-mini>） |
| `sr-wallpaper` | 碎界互動桌布專案（<https://github.com/Hoshivel/sr-wallpaper>） |
| `sr-mc` | Minecraft Java Edition `1.7.10`／`1.12.2`／`1.16.5–26.4`（<https://github.com/Hoshivel/sr-mc>） |
| `sr-dst` | Don't Starve Together 衍生模組（<https://github.com/Hoshivel/sr-dst>） |
| `sr-balatro` | Balatro 衍生模組（<https://github.com/Hoshivel/sr-balatro>） |
| `sr-mindustry` | Mindustry 衍生模組（<https://github.com/Hoshivel/sr-mindustry>） |
| `sr-terraria` | Terraria 衍生模組（<https://github.com/Hoshivel/sr-terraria>） |
| `sr-stardew` | Stardew Valley 衍生模組（<https://github.com/Hoshivel/sr-stardew>） |
| `sr-sts` | Slay the Spire 衍生模組（<https://github.com/Hoshivel/sr-sts>） |

---

## 相關連結與授權

- 官方網站：<https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme>
- Hoshivel 入口：<https://hoshivel.com/?utm_source=sr_terraria&utm_medium=readme>
- 問題回報：<https://github.com/Hoshivel/sr-terraria/issues>
- 本機編譯與發布：[`docs/publishing.md`](./docs/publishing.md)
- 授權條款：[Apache License 2.0](./LICENSE)
