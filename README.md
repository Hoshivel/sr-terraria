# Shattered Realms (碎界) for Terraria (`sr-terraria`)

[✦ 碎界官網](https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme) · [▶ 網頁免登入試玩](https://demo.sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme) · [Minecraft (sr-mc)](https://github.com/Hoshivel/sr-mc) · [2D 微縮版 (sr-mini)](https://github.com/Hoshivel/sr-mini) · [互動桌布 (sr-wallpaper)](https://github.com/Hoshivel/sr-wallpaper)

專為 **Terraria（tModLoader 1.4.4）** 設計的「碎界元素法杖與隨身星盤」模組：結合 **5 把元素符印法杖**、**6 大地形元素連鎖反應**、**可存檔復原的安全地形追蹤器**，以及隨時按 **`K`** 開啟的獨立 **6×6「碎界星盤」** 解謎／無盡波次小遊戲。

> **English Summary:** *Shattered Realms: Elemental Staves (`sr-terraria` v0.1.0)* brings 5 elemental rune staves, 6 terrain reactions, safe temporary-terrain restoration (persisted across save/load), and the standalone 6×6 *Shattered Astrolabe* puzzle & endless roguelite board (`K` hotkey or craftable item) to **Terraria / tModLoader 1.4.4**. The deterministic `.NET 8` core library (`SrTerraria.Core`) builds and passes xUnit tests with zero Terraria DLL dependencies.

---

## 核心特色（v0.1.0）

- **5 把元素符印法杖**（皆可於前期工作台以原版素材合成）：
  - **烈焰符印法杖** (`FlameRuneStaff`)：點燃草叢／藤蔓（受 `MaxWildfireRing` 上限限制）、引爆中毒／荊棘目標、蒸發水流與岩漿成蒸氣、融化冰雪。
  - **寒霜符印法杖** (`FrostRuneStaff`)：凍結 3×3 水面成臨時冰橋、熄滅火把產生蒸氣、對已寒霜／霜焰目標觸發碎裂額外傷害。
  - **築牆符印法杖** (`WallRuneStaff`)：升起臨時 3 格高石磚掩體，計時結束後安全復原原始地形。
  - **荊棘符印法杖** (`VineRuneStaff`)：喚出臨時荊棘減速並毒傷敵人，搭配烈焰法杖觸發 **荊棘燃爆**。
  - **界躍符印法杖** (`RiftRuneStaff`)：共用核心 `ComputeRiftKnockback` 算法，施加方向性震退、撞牆額外傷害與暈眩。
- **隨身星盤** (`ShatteredAstrolabeItem` / 預設快捷鍵 **`K`**)：
  - 獨立三頁 UI：**`▶ 碎界星盤`**（互動 6×6 棋盤、符印與方向選擇）、**`✦ 元素圖鑑`**（六大反應速查）、**`🌐 關於碎界 & 導航`**（白名單 HTTPS 連結二次確認預覽）。
  - 內建 **6 道 1–2 步手工解謎關卡**（涵蓋全部 6 大反應：`WildfireSpread`、`VineBurnDetonation`、`FrostFreezeAndShatter`、`SteamCloud`、`RiftChasmKill`、`RiftWallSlam`），皆經 xUnit 測試確定性證明可解。
  - **無盡波次模式**：確定性 `SplitMix64` 種子生成波次，清波觸發 **3 選 1 遺物草案**（`WildfireAmp`、`PermafrostShatter`、`GaleStride`、`DoubleKnockback`）。
- **安全地形復原與存檔持久化**：
  - `TerrariaReactionEngine` 嚴格保護原始地形：重疊施法不覆蓋最早的原生快照，超出 `MaxTempTiles` 時按最早到期順序自動復原，並透過 `TagCompound` 在世界存檔／讀檔時完整保留待復原方塊。
  - 自動避開寶箱、容器與 `Main.tileFrameImportant` 多格方塊。
- **4 語完整對齊**：`en-US`、`zh-Hans`、`zh-Hant`、`ja-JP` 100% 鍵值對齊。

---

## 專案架構

```text
sr-terraria/
├── SrTerraria.sln                 # 僅含 SrTerraria.Core 與 xUnit 測試（不含 mod/）
├── src/SrTerraria.Core/           # 零相依 .NET 8 確定性核心（星盤、復原引擎、連結白名單）
├── tests/SrTerraria.Core.Tests/   # xUnit 單元測試（固定版本）
├── mod/                           # tModLoader 1.4.4 模組原始碼、在地化與決定性 PNG 貼圖
├── scripts/
│   ├── gen-assets.mjs             # 零相依決定性像素風 PNG 產生器
│   └── verify-mod.mjs             # 零相依驗證器與原始碼壓縮包封裝器
├── docs/publishing.md             # tModLoader 本機編譯與 Workshop 上架指南
└── .github/workflows/             # CI、CodeQL/Gitleaks/Trivy 安全掃描與 Tag Release
```

---

## 驗證與狀態

```sh
dotnet build SrTerraria.sln --configuration Release
dotnet test SrTerraria.sln --configuration Release --no-build
node scripts/gen-assets.mjs --check
node scripts/verify-mod.mjs
```

| 項目 | 狀態 | 說明 |
| --- | --- | --- |
| `.NET 8 Core` 建置與 xUnit 測試 | 已通過 | `SrTerraria.sln` 零警告編譯，涵蓋 6 解謎、6 反應、無盡模式、安全復原、連結白名單與邊界條件 |
| 決定性 PNG 貼圖（8 張） | 已通過 | `node scripts/gen-assets.mjs --check` 逐位元組一致 |
| 四語 HJSON 與 C# 衛生掃描 | 已通過 | 4 語 100% 對齊，無 1.3 過時 API、無私有拓撲或版權 DLL |
| 原始碼壓縮包封裝 | 已通過 | `dist/sr-terraria-0.1.0-modsource.zip` + `SHA256SUMS.txt` |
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
- 問題回報：<https://github.com/Hoshivel/sr-terraria/issues>
- 本機編譯與發布：[`docs/publishing.md`](./docs/publishing.md)
- 授權條款：[Apache License 2.0](./LICENSE)
