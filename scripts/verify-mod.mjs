#!/usr/bin/env node
// Zero-dependency verifier and deterministic mod-source packager for sr-terraria v1.0.0.
import crypto from "node:crypto";
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";
import { EXPECTED_ASSET_DIMENSIONS, generateAllAssets } from "./gen-assets.mjs";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(__dirname, "..");

const errors = [];
const fail = (msg) => errors.push(msg);

const CRC_TABLE = (() => {
  const table = new Uint32Array(256);
  for (let i = 0; i < 256; i++) {
    let c = i;
    for (let j = 0; j < 8; j++) {
      c = (c & 1) !== 0 ? (0xedb88320 ^ (c >>> 1)) >>> 0 : c >>> 1;
    }
    table[i] = c >>> 0;
  }
  return table;
})();

function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) {
    c = (CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8)) >>> 0;
  }
  return (c ^ 0xffffffff) >>> 0;
}

function verifyPng(relPath, expectedBytes, expectedW, expectedH) {
  const abs = path.join(rootDir, relPath);
  if (!fs.existsSync(abs)) {
    fail(`Missing PNG asset: ${relPath}`);
    return;
  }
  const buf = fs.readFileSync(abs);
  if (!buf.equals(expectedBytes)) {
    fail(`PNG is not byte-identical to deterministic generator: ${relPath}`);
    return;
  }
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  if (buf.length < 33 || !buf.subarray(0, 8).equals(sig)) {
    fail(`Invalid PNG signature: ${relPath}`);
    return;
  }
  let offset = 8;
  let sawIhdr = false;
  let sawIend = false;
  while (offset + 8 <= buf.length) {
    const len = buf.readUInt32BE(offset);
    const type = buf.subarray(offset + 4, offset + 8).toString("ascii");
    const dataStart = offset + 8;
    const dataEnd = dataStart + len;
    if (dataEnd + 4 > buf.length) {
      fail(`Truncated PNG chunk (${type}) in ${relPath}`);
      return;
    }
    const storedCrc = buf.readUInt32BE(dataEnd);
    const computedCrc = crc32(buf.subarray(offset + 4, dataEnd));
    if (storedCrc !== computedCrc) {
      fail(`Invalid CRC for chunk ${type} in ${relPath}`);
      return;
    }
    if (type === "IHDR") {
      sawIhdr = true;
      const w = buf.readUInt32BE(dataStart);
      const h = buf.readUInt32BE(dataStart + 4);
      if (w !== expectedW || h !== expectedH) {
        fail(`PNG ${relPath} dimensions ${w}x${h} != expected ${expectedW}x${expectedH}`);
      }
    } else if (type === "IEND") {
      sawIend = true;
    }
    offset = dataEnd + 4;
  }
  if (!sawIhdr || !sawIend) {
    fail(`PNG missing IHDR or IEND chunk: ${relPath}`);
  }
}

function parseHjsonFlat(text, fileLabel) {
  const result = new Map();
  const stack = [];
  const lines = text.replace(/\r\n/g, "\n").split("\n");

  for (let i = 0; i < lines.length; i++) {
    const lineNo = i + 1;
    const raw = lines[i].trim();
    if (!raw || raw.startsWith("//") || raw.startsWith("#")) {
      continue;
    }

    if (raw === "}") {
      if (stack.length === 0) {
        fail(`${fileLabel}:${lineNo}: unmatched closing brace '}'`);
        continue;
      }
      stack.pop();
      continue;
    }

    const openMatch = raw.match(/^([A-Za-z0-9_.-]+)\s*:\s*\{$/);
    if (openMatch) {
      stack.push(openMatch[1]);
      continue;
    }

    const kvMatch = raw.match(/^([A-Za-z0-9_.-]+)\s*:\s*(.*)$/);
    if (!kvMatch) {
      fail(`${fileLabel}:${lineNo}: unrecognized HJSON syntax: ${raw}`);
      continue;
    }

    const key = kvMatch[1];
    let value = kvMatch[2].trim();
    if (value.startsWith("\"")) {
      if (!value.endsWith("\"") || value.length < 2) {
        fail(`${fileLabel}:${lineNo}: unterminated quoted string for key '${key}'`);
        continue;
      }
      value = value.slice(1, -1);
    }

    const fullKey = [...stack, key].join(".");
    if (result.has(fullKey)) {
      fail(`${fileLabel}:${lineNo}: duplicate HJSON key '${fullKey}'`);
    }
    if (!value) {
      fail(`${fileLabel}:${lineNo}: empty HJSON value for key '${fullKey}'`);
    }
    result.set(fullKey, value);
  }

  if (stack.length > 0) {
    fail(`${fileLabel}: unclosed HJSON braces for [${stack.join(".")}]`);
  }

  return result;
}

function walkFiles(dir, predicate = () => true) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      if (["bin", "obj", "dist", "node_modules", ".git"].includes(entry.name)) continue;
      out.push(...walkFiles(full, predicate));
    } else if (predicate(full)) {
      out.push(full);
    }
  }
  return out.sort();
}

function buildDeterministicZip(entries) {
  const dosTime = 0x0000;
  const dosDate = 0x0021;
  const localParts = [];
  const centralParts = [];
  let offset = 0;

  for (const { name, data } of entries) {
    const nameBuf = Buffer.from(name.replace(/\\/g, "/"), "utf8");
    const crc = crc32(data);
    const compressed = zlib.deflateRawSync(data, { level: 9 });
    const useDeflate = compressed.length < data.length;
    const method = useDeflate ? 8 : 0;
    const payload = useDeflate ? compressed : data;

    const lfh = Buffer.alloc(30);
    lfh.writeUInt32LE(0x04034b50, 0);
    lfh.writeUInt16LE(20, 4);
    lfh.writeUInt16LE(0x0800, 6);
    lfh.writeUInt16LE(method, 8);
    lfh.writeUInt16LE(dosTime, 10);
    lfh.writeUInt16LE(dosDate, 12);
    lfh.writeUInt32LE(crc, 14);
    lfh.writeUInt32LE(payload.length, 18);
    lfh.writeUInt32LE(data.length, 22);
    lfh.writeUInt16LE(nameBuf.length, 26);
    lfh.writeUInt16LE(0, 28);

    localParts.push(lfh, nameBuf, payload);

    const cdh = Buffer.alloc(46);
    cdh.writeUInt32LE(0x02014b50, 0);
    cdh.writeUInt16LE(20, 4);
    cdh.writeUInt16LE(20, 6);
    cdh.writeUInt16LE(0x0800, 8);
    cdh.writeUInt16LE(method, 10);
    cdh.writeUInt16LE(dosTime, 12);
    cdh.writeUInt16LE(dosDate, 14);
    cdh.writeUInt32LE(crc, 16);
    cdh.writeUInt32LE(payload.length, 20);
    cdh.writeUInt32LE(data.length, 24);
    cdh.writeUInt16LE(nameBuf.length, 28);
    cdh.writeUInt16LE(0, 30);
    cdh.writeUInt16LE(0, 32);
    cdh.writeUInt16LE(0, 34);
    cdh.writeUInt16LE(0, 36);
    cdh.writeUInt32LE(0, 38);
    cdh.writeUInt32LE(offset, 42);

    centralParts.push(cdh, nameBuf);
    offset += lfh.length + nameBuf.length + payload.length;
  }

  const centralDir = Buffer.concat(centralParts);
  const eocd = Buffer.alloc(22);
  eocd.writeUInt32LE(0x06054b50, 0);
  eocd.writeUInt16LE(0, 4);
  eocd.writeUInt16LE(0, 6);
  eocd.writeUInt16LE(entries.length, 8);
  eocd.writeUInt16LE(entries.length, 10);
  eocd.writeUInt32LE(centralDir.length, 12);
  eocd.writeUInt32LE(offset, 16);
  eocd.writeUInt16LE(0, 20);

  return Buffer.concat([...localParts, centralDir, eocd]);
}

// 1. Verify PNG assets & exact dimensions.
const expectedAssets = generateAllAssets();
for (const [relPath, bytes] of expectedAssets.entries()) {
  const dims = EXPECTED_ASSET_DIMENSIONS.get(relPath);
  if (!dims) {
    fail(`Missing expected dimension entry for ${relPath}`);
    continue;
  }
  verifyPng(relPath, bytes, dims[0], dims[1]);
}

// 2. Verify package.json (zero deps), mod/build.txt, and csproj versions.
const pkg = JSON.parse(fs.readFileSync(path.join(rootDir, "package.json"), "utf8"));
for (const depKey of ["dependencies", "devDependencies", "peerDependencies"]) {
  if (pkg[depKey] && Object.keys(pkg[depKey]).length > 0) {
    fail(`package.json must stay zero-dependency (found ${depKey})`);
  }
}

const buildTxtPath = path.join(rootDir, "mod/build.txt");
if (!fs.existsSync(buildTxtPath)) {
  fail("Missing mod/build.txt");
} else {
  const buildMap = new Map();
  for (const line of fs.readFileSync(buildTxtPath, "utf8").split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed) continue;
    const eq = trimmed.indexOf("=");
    if (eq === -1) {
      fail(`Invalid line in mod/build.txt: ${trimmed}`);
      continue;
    }
    buildMap.set(trimmed.slice(0, eq).trim(), trimmed.slice(eq + 1).trim());
  }
  const requiredKeys = ["displayName", "author", "version", "homepage", "hideCode", "hideResources", "includeSource"];
  for (const k of requiredKeys) {
    if (!buildMap.has(k) || !buildMap.get(k)) {
      fail(`mod/build.txt missing required key '${k}'`);
    }
  }
  if (buildMap.get("version") !== pkg.version) {
    fail(`Version mismatch: mod/build.txt=${buildMap.get("version")} vs package.json=${pkg.version}`);
  }
  const expectedHomepage = "https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about";
  if (buildMap.get("homepage") !== expectedHomepage) {
    fail(`mod/build.txt homepage mismatch: ${buildMap.get("homepage")}`);
  }
}

for (const csprojRel of ["src/SrTerraria.Core/SrTerraria.Core.csproj", "mod/SrTerraria.csproj"]) {
  const csprojText = fs.readFileSync(path.join(rootDir, csprojRel), "utf8");
  const verMatch = csprojText.match(/<Version>([^<]+)<\/Version>/);
  if (!verMatch || verMatch[1].trim() !== pkg.version) {
    fail(`${csprojRel} <Version> (${verMatch ? verMatch[1] : "missing"}) != package.json (${pkg.version})`);
  }
}

// 3. Verify 1:1 parity between src/SrTerraria.Core/**/*.cs and mod/SrTerraria.csproj Compile links.
const coreDir = path.join(rootDir, "src/SrTerraria.Core");
const coreRelFiles = walkFiles(coreDir, (f) => f.endsWith(".cs"))
  .map((f) => path.relative(coreDir, f).replace(/\\/g, "/"))
  .sort();

const modCsprojText = fs.readFileSync(path.join(rootDir, "mod/SrTerraria.csproj"), "utf8");
const linkedCoreFiles = [];
for (const m of modCsprojText.matchAll(/<Compile\s+Include="\.\.\\src\\SrTerraria\.Core\\([^"]+)"\s+Link="Core\\([^"]+)"\s*\/>/g)) {
  const incNorm = m[1].replace(/\\/g, "/");
  const linkNorm = m[2].replace(/\\/g, "/");
  if (incNorm !== linkNorm) {
    fail(`mod/SrTerraria.csproj mismatched Core link: Include=${incNorm} vs Link=${linkNorm}`);
  }
  linkedCoreFiles.push(incNorm);
}
linkedCoreFiles.sort();
if (JSON.stringify(coreRelFiles) !== JSON.stringify(linkedCoreFiles)) {
  fail(`1:1 Core parity mismatch: src/SrTerraria.Core=[${coreRelFiles.join(", ")}] vs mod/SrTerraria.csproj=[${linkedCoreFiles.join(", ")}]`);
}

// 4. Verify 4-locale HJSON key parity.
const locales = ["en-US", "zh-Hans", "zh-Hant", "ja-JP"];
const localeMaps = new Map();
for (const loc of locales) {
  const rel = `mod/Localization/${loc}.hjson`;
  const abs = path.join(rootDir, rel);
  if (!fs.existsSync(abs)) {
    fail(`Missing localization file: ${rel}`);
    continue;
  }
  const buf = fs.readFileSync(abs);
  if (buf.length >= 3 && buf[0] === 0xef && buf[1] === 0xbb && buf[2] === 0xbf) {
    fail(`Localization file must be UTF-8 without BOM: ${rel}`);
  }
  localeMaps.set(loc, parseHjsonFlat(buf.toString("utf8"), rel));
}

if (localeMaps.size === locales.length) {
  const baseKeys = [...localeMaps.get("en-US").keys()].sort();
  const baseSet = new Set(baseKeys);
  for (const loc of locales.slice(1)) {
    const locMap = localeMaps.get(loc);
    for (const k of baseKeys) {
      if (!locMap.has(k)) fail(`Localization ${loc} missing key '${k}'`);
    }
    for (const k of locMap.keys()) {
      if (!baseSet.has(k)) fail(`Localization ${loc} has extra key '${k}' not in en-US`);
    }
  }
}

// 5. Verify C# hygiene, banned 1.3/1.4.3/network/Process.Start APIs, and ALL referenced + ModItem/ModTile localization keys.
const csFiles = [
  ...walkFiles(path.join(rootDir, "src"), (f) => f.endsWith(".cs")),
  ...walkFiles(path.join(rootDir, "mod"), (f) => f.endsWith(".cs")),
];
const referencedLocKeys = new Set();
const enMap = localeMaps.get("en-US") ?? new Map();

for (const abs of csFiles) {
  const rel = path.relative(rootDir, abs).replace(/\\/g, "/");
  const text = fs.readFileSync(abs, "utf8");
  const isCore = rel.startsWith("src/");

  if (isCore) {
    if (/\bMath\.random\b/.test(text)) fail(`Core hygiene violation (Math.random): ${rel}`);
    if (/\bnew\s+Random\s*\(\s*\)/.test(text)) fail(`Core hygiene violation (unseeded Random): ${rel}`);
    if (/\bRandom\.Shared\b/.test(text)) fail(`Core hygiene violation (Random.Shared): ${rel}`);
    if (/\bDateTime\.Now\b/.test(text)) fail(`Core hygiene violation (DateTime.Now): ${rel}`);
    if (/\bDateTime\.UtcNow\b/.test(text)) fail(`Core hygiene violation (DateTime.UtcNow): ${rel}`);
    if (/\bDateTimeOffset\b/.test(text)) fail(`Core hygiene violation (DateTimeOffset): ${rel}`);
    if (/\bGuid\.NewGuid\b/.test(text)) fail(`Core hygiene violation (Guid.NewGuid): ${rel}`);
    if (/\bEnvironment\.TickCount\b/.test(text)) fail(`Core hygiene violation (Environment.TickCount): ${rel}`);
    if (/\bSystem\.Threading\.Lock\b|\b\.CountBy\s*\(|\b\.AggregateBy\s*\(/.test(text)) {
      fail(`Core .NET 8 compatibility violation (uses .NET 9/10 API): ${rel}`);
    }
  }

  const bannedPatterns = [
    [/\.active\s*\(\s*\)/, ".active()"],
    [/\.lava\s*\(\s*\)/, ".lava()"],
    [/\btile\.type\b/, "tile.type"],
    [/\btile\.liquid\b/, "tile.liquid"],
    [/\bTileID\.Vine\b/, "TileID.Vine (use TileID.Vines / TileID.JungleVines)"],
    [/\bMain\.PlaySound\b/, "Main.PlaySound"],
    [/\.OnClick\s*\+=/, "OnClick (use OnLeftClick)"],
    [/\[Label\s*\(/, "[Label(...)]"],
    [/\[Tooltip\s*\(/, "[Tooltip(...)]"],
    [/\bTileObjectData\.TopLeft\b/, "TileObjectData.TopLeft (non-existent in 1.4.4)"],
    [/\bZoneUnderworld\b(?!Height)/, "ZoneUnderworld (use ZoneUnderworldHeight)"],
    [/\boverride\s+void\s+(?:WriteExtraData|ReadExtraData)\b/, "WriteExtraData/ReadExtraData (use NetSend/NetReceive)"],
    [/\bProcess\.Start\b/, "Process.Start"],
    [/\b(?:HttpClient|WebClient|System\.Net\.Sockets)\b/, "Direct network API"],
  ];
  for (const [re, label] of bannedPatterns) {
    if (re.test(text)) {
      fail(`Banned/obsolete API '${label}' in ${rel}`);
    }
  }

  for (const m of text.matchAll(/["']\$?(Mods\.SrTerraria\.[A-Za-z0-9_.]+)["']/g)) {
    referencedLocKeys.add(m[1]);
  }

  // Require localization keys for every ModItem & ModTile class.
  for (const m of text.matchAll(/\bclass\s+([A-Za-z0-9_]+)\s*:\s*ModItem\b/g)) {
    referencedLocKeys.add(`Mods.SrTerraria.Items.${m[1]}.DisplayName`);
    referencedLocKeys.add(`Mods.SrTerraria.Items.${m[1]}.Tooltip`);
  }
  for (const m of text.matchAll(/\bclass\s+([A-Za-z0-9_]+)\s*:\s*ModTile\b/g)) {
    referencedLocKeys.add(`Mods.SrTerraria.Tiles.${m[1]}.MapEntry`);
  }
}

// Require localization keys for all 24 CardId and 12 ExpeditionRelicId enum members.
const modelsText = fs.readFileSync(path.join(coreDir, "ExpeditionModels.cs"), "utf8");
const cardEnumMatch = modelsText.match(/public\s+enum\s+CardId\s*\{([^}]+)\}/);
if (cardEnumMatch) {
  for (const m of cardEnumMatch[1].matchAll(/^\s*([A-Za-z0-9_]+)\s*=/gm)) {
    referencedLocKeys.add(`Mods.SrTerraria.UI.Card_${m[1]}`);
  }
}
const relicEnumMatch = modelsText.match(/public\s+enum\s+ExpeditionRelicId\s*\{([^}]+)\}/);
if (relicEnumMatch) {
  for (const m of relicEnumMatch[1].matchAll(/^\s*([A-Za-z0-9_]+)\s*=/gm)) {
    referencedLocKeys.add(`Mods.SrTerraria.UI.ExpRelic_${m[1]}`);
  }
}
for (let t = 0; t < 8; t++) {
  referencedLocKeys.add(`Mods.SrTerraria.UI.TrialTitle_${t}`);
  referencedLocKeys.add(`Mods.SrTerraria.UI.TrialHint_${t}`);
}

for (const k of [...referencedLocKeys].sort()) {
  if (!enMap.has(k)) {
    fail(`Missing localization key '${k}'`);
  }
}

// Check no bundled copyrighted DLLs or stray .tmod files.
const dllFiles = walkFiles(rootDir, (f) => /\.(dll|tmod)$/i.test(f));
const distStrays = fs.existsSync(path.join(rootDir, "dist"))
  ? fs.readdirSync(path.join(rootDir, "dist")).filter((n) => /\.(dll|tmod)$/i.test(n)).map((n) => `dist/${n}`)
  : [];
const allBinaries = [...dllFiles.map((f) => path.relative(rootDir, f)), ...distStrays];
if (allBinaries.length > 0) {
  fail(`Forbidden binary file(s) found: ${allBinaries.join(", ")}`);
}

// 6. Public-repo boundary & zero devbox path leak scan across source, scripts, and docs.
const textFiles = walkFiles(rootDir, (f) =>
  /\.(cs|csproj|sln|hjson|txt|md|mjs|json|yml|yaml)$/i.test(f) && !f.endsWith("scripts/verify-mod.mjs")
);
const forbiddenPatterns = [
  [/\b(?:10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3})\b/, "private IPv4"],
  [/-----BEGIN [A-Z ]*PRIVATE KEY-----/, "private key"],
  [/\b(?:ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|AKIA[0-9A-Z]{16})\b/, "token/secret"],
  [/\b(?:hoshi-data|hoshi-deploy|hoshi-identity|hoshi-mail|hoshi-admin|hoshi-svc|hoshi-build|hoshi-ci-self|hoshi-platform-sdk|hoshi-platform-standards)\b/, "internal platform repo name"],
  [/workspace\//, "internal workspace/ reference"],
  [new RegExp("/" + "home/"), "hardcoded /home/ path"],
  [new RegExp("\\." + "gemini"), "hardcoded .gemini path"],
  [new RegExp("session" + "_"), "hardcoded session_ path"],
];
for (const abs of textFiles) {
  const rel = path.relative(rootDir, abs).replace(/\\/g, "/");
  const text = fs.readFileSync(abs, "utf8");
  for (const [re, label] of forbiddenPatterns) {
    if (re.test(text)) {
      fail(`Public-repo boundary violation (${label}) in ${rel}`);
    }
  }
}

// 7. Check LICENSE and SrTerraria.sln boundary.
if (!fs.existsSync(path.join(rootDir, "LICENSE"))) {
  fail("Missing LICENSE file");
}
const slnPath = path.join(rootDir, "SrTerraria.sln");
if (!fs.existsSync(slnPath)) {
  fail("Missing SrTerraria.sln");
} else {
  const slnText = fs.readFileSync(slnPath, "utf8");
  if (/mod[\\/]+SrTerraria\.csproj/i.test(slnText)) {
    fail("SrTerraria.sln must NOT include mod/SrTerraria.csproj");
  }
}

if (errors.length > 0) {
  console.error(`[FAIL] Verification failed with ${errors.length} error(s):`);
  for (const e of errors) console.error(`  - ${e}`);
  process.exit(1);
}

// 8. Package directly buildable ModSources/SrTerraria zip + SHA256SUMS.txt (verified deterministic via double-build).
const distDir = path.join(rootDir, "dist");
fs.mkdirSync(distDir, { recursive: true });

const modDir = path.join(rootDir, "mod");

function assemblePackageEntries() {
  const list = [];
  for (const abs of walkFiles(modDir)) {
    const relInMod = path.relative(modDir, abs).replace(/\\/g, "/");
    let data = fs.readFileSync(abs);
    if (relInMod === "SrTerraria.csproj") {
      const xml = data
        .toString("utf8")
        .replace(/\s*<ItemGroup>\s*(?:<Compile\s+Include="\.\.\\src\\SrTerraria\.Core\\[^"]+"\s+Link="[^"]+"\s*\/>\s*)+<\/ItemGroup>/g, "");
      if (/src\\SrTerraria\.Core|src\/SrTerraria\.Core/.test(xml)) {
        throw new Error("Failed to rewrite packaged SrTerraria.csproj to remove external Core links.");
      }
      data = Buffer.from(xml, "utf8");
    }
    list.push({ name: relInMod, data });
  }

  for (const relCore of coreRelFiles) {
    const abs = path.join(coreDir, relCore);
    list.push({ name: `Core/${relCore}`, data: fs.readFileSync(abs) });
  }

  list.push({ name: "LICENSE", data: fs.readFileSync(path.join(rootDir, "LICENSE")) });
  list.sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0));
  return list;
}

const entries1 = assemblePackageEntries();
const entries2 = assemblePackageEntries();
const zipBytes1 = buildDeterministicZip(entries1);
const zipBytes2 = buildDeterministicZip(entries2);
if (!zipBytes1.equals(zipBytes2)) {
  console.error("[FAIL] Deterministic double-build zip mismatch!");
  process.exit(1);
}

const zipName = `sr-terraria-${pkg.version}-modsource.zip`;
fs.writeFileSync(path.join(distDir, zipName), zipBytes1);

const zipSha = crypto.createHash("sha256").update(zipBytes1).digest("hex");
fs.writeFileSync(path.join(distDir, "SHA256SUMS.txt"), `${zipSha}  ${zipName}\n`);

console.log(`[OK] PNG assets verified: ${expectedAssets.size}`);
console.log(`[OK] Core <-> mod/SrTerraria.csproj <-> zip 1:1 parity verified: ${coreRelFiles.length} files`);
console.log(`[OK] Locales verified with 100% parity: ${locales.join(", ")} (${enMap.size} keys each)`);
console.log(`[OK] Referenced & content localization keys verified: ${referencedLocKeys.size}`);
console.log(`[OK] Deterministic double-build verified: dist/${zipName} (${zipBytes1.length} bytes, ${entries1.length} entries)`);
console.log(`[OK] SHA256: ${zipSha}`);
