#!/usr/bin/env node
// Deterministic zero-dependency 1280x720 showcase preview renderer for sr-terraria v1.0.0.
// Reads real generated pixel-art PNG assets from mod/ and composites 4 rich exhibition previews.
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";
import { encodePng } from "./gen-assets.mjs";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(__dirname, "..");

function parseOutDir(argv) {
  for (let i = 2; i < argv.length; i++) {
    if (argv[i] === "--out" && argv[i + 1]) {
      return path.resolve(argv[i + 1]);
    }
    if (argv[i].startsWith("--out=")) {
      return path.resolve(argv[i].slice("--out=".length));
    }
  }
  return path.join(rootDir, "dist", "previews");
}

function decodePng(filePath) {
  const buf = fs.readFileSync(filePath);
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  if (!buf.subarray(0, 8).equals(sig)) {
    throw new Error(`Invalid PNG: ${filePath}`);
  }
  let offset = 8;
  let w = 0;
  let h = 0;
  const idatParts = [];
  while (offset + 8 <= buf.length) {
    const len = buf.readUInt32BE(offset);
    const type = buf.subarray(offset + 4, offset + 8).toString("ascii");
    const data = buf.subarray(offset + 8, offset + 8 + len);
    if (type === "IHDR") {
      w = data.readUInt32BE(0);
      h = data.readUInt32BE(4);
    } else if (type === "IDAT") {
      idatParts.push(data);
    }
    offset += 12 + len;
  }
  const raw = zlib.inflateSync(Buffer.concat(idatParts));
  const rgba = Buffer.alloc(w * h * 4);
  const stride = w * 4;
  for (let y = 0; y < h; y++) {
    const filter = raw[y * (stride + 1)];
    if (filter !== 0) {
      throw new Error(`Unsupported PNG filter ${filter} in ${filePath}`);
    }
    raw.copy(rgba, y * stride, y * (stride + 1) + 1, (y + 1) * (stride + 1));
  }
  return { w, h, buf: rgba };
}

// Crisp 5x7 pixel bitmap font for clean uppercase/lowercase/digit/symbol labels.
const FONT5X7 = {
  " ": [0, 0, 0, 0, 0, 0, 0],
  "A": [14, 17, 17, 31, 17, 17, 17],
  "B": [30, 17, 17, 30, 17, 17, 30],
  "C": [14, 17, 16, 16, 16, 17, 14],
  "D": [28, 18, 17, 17, 17, 18, 28],
  "E": [31, 16, 16, 30, 16, 16, 31],
  "F": [31, 16, 16, 30, 16, 16, 16],
  "G": [14, 17, 16, 23, 17, 17, 15],
  "H": [17, 17, 17, 31, 17, 17, 17],
  "I": [14, 4, 4, 4, 4, 4, 14],
  "J": [7, 2, 2, 2, 18, 18, 12],
  "K": [17, 18, 20, 24, 20, 18, 17],
  "L": [16, 16, 16, 16, 16, 16, 31],
  "M": [17, 27, 21, 21, 17, 17, 17],
  "N": [17, 25, 21, 19, 17, 17, 17],
  "O": [14, 17, 17, 17, 17, 17, 14],
  "P": [30, 17, 17, 30, 16, 16, 16],
  "Q": [14, 17, 17, 17, 21, 18, 13],
  "R": [30, 17, 17, 30, 20, 18, 17],
  "S": [15, 16, 16, 14, 1, 1, 30],
  "T": [31, 4, 4, 4, 4, 4, 4],
  "U": [17, 17, 17, 17, 17, 17, 14],
  "V": [17, 17, 17, 17, 17, 10, 4],
  "W": [17, 17, 17, 21, 21, 27, 17],
  "X": [17, 17, 10, 4, 10, 17, 17],
  "Y": [17, 17, 10, 4, 4, 4, 4],
  "Z": [31, 1, 2, 4, 8, 16, 31],
  "0": [14, 17, 19, 21, 25, 17, 14],
  "1": [4, 12, 4, 4, 4, 4, 14],
  "2": [14, 17, 1, 6, 8, 16, 31],
  "3": [30, 1, 1, 14, 1, 1, 30],
  "4": [2, 6, 10, 18, 31, 2, 2],
  "5": [31, 16, 30, 1, 1, 17, 14],
  "6": [14, 16, 30, 17, 17, 17, 14],
  "7": [31, 1, 2, 4, 8, 8, 8],
  "8": [14, 17, 17, 14, 17, 17, 14],
  "9": [14, 17, 17, 15, 1, 1, 14],
  ".": [0, 0, 0, 0, 0, 12, 12],
  ",": [0, 0, 0, 0, 0, 4, 8],
  ":": [0, 4, 4, 0, 4, 4, 0],
  "-": [0, 0, 0, 31, 0, 0, 0],
  "+": [0, 4, 4, 31, 4, 4, 0],
  "/": [1, 2, 2, 4, 8, 8, 16],
  "(": [2, 4, 8, 8, 8, 4, 2],
  ")": [8, 4, 2, 2, 2, 4, 8],
  "[": [14, 8, 8, 8, 8, 8, 14],
  "]": [14, 2, 2, 2, 2, 2, 14],
  "%": [25, 25, 2, 4, 8, 19, 19],
  "*": [0, 21, 14, 31, 14, 21, 0],
  "&": [12, 18, 20, 8, 21, 18, 13],
  "|": [4, 4, 4, 4, 4, 4, 4],
  "!": [4, 4, 4, 4, 4, 0, 4],
  "#": [10, 31, 10, 10, 31, 10, 0],
  ">": [8, 4, 2, 1, 2, 4, 8],
  "<": [2, 4, 8, 16, 8, 4, 2],
};

function makeSurface(w, h) {
  const buf = Buffer.alloc(w * h * 4);
  const blend = (x, y, r, g, b, a = 255) => {
    const ix = Math.round(x);
    const iy = Math.round(y);
    if (ix < 0 || ix >= w || iy < 0 || iy >= h || a <= 0) return;
    const o = (iy * w + ix) * 4;
    if (a === 255) {
      buf[o] = r;
      buf[o + 1] = g;
      buf[o + 2] = b;
      buf[o + 3] = 255;
      return;
    }
    const sa = a / 255;
    const da = buf[o + 3] / 255;
    const oa = sa + da * (1 - sa);
    if (oa <= 0) return;
    buf[o] = Math.round((r * sa + buf[o] * da * (1 - sa)) / oa);
    buf[o + 1] = Math.round((g * sa + buf[o + 1] * da * (1 - sa)) / oa);
    buf[o + 2] = Math.round((b * sa + buf[o + 2] * da * (1 - sa)) / oa);
    buf[o + 3] = Math.round(oa * 255);
  };
  const fillRect = (x0, y0, rw, rh, col) => {
    const [r, g, b, a = 255] = col;
    for (let y = Math.max(0, y0); y < Math.min(h, y0 + rh); y++) {
      for (let x = Math.max(0, x0); x < Math.min(w, x0 + rw); x++) {
        blend(x, y, r, g, b, a);
      }
    }
  };
  const fillGradV = (x0, y0, rw, rh, topCol, botCol) => {
    for (let y = 0; y < rh; y++) {
      const t = rh <= 1 ? 0 : y / (rh - 1);
      const r = Math.round(topCol[0] + (botCol[0] - topCol[0]) * t);
      const g = Math.round(topCol[1] + (botCol[1] - topCol[1]) * t);
      const b = Math.round(topCol[2] + (botCol[2] - topCol[2]) * t);
      fillRect(x0, y0 + y, rw, 1, [r, g, b, 255]);
    }
  };
  const strokeRect = (x0, y0, rw, rh, col, t = 2) => {
    fillRect(x0, y0, rw, t, col);
    fillRect(x0, y0 + rh - t, rw, t, col);
    fillRect(x0, y0, t, rh, col);
    fillRect(x0 + rw - t, y0, t, rh, col);
  };
  const drawPanel = (x0, y0, rw, rh, fill, border, t = 2) => {
    fillRect(x0, y0, rw, rh, fill);
    strokeRect(x0, y0, rw, rh, border, t);
  };
  const drawGlow = (cx, cy, rad, col) => {
    const [r, g, b, maxA] = col;
    for (let y = Math.max(0, Math.floor(cy - rad)); y <= Math.min(h - 1, Math.ceil(cy + rad)); y++) {
      for (let x = Math.max(0, Math.floor(cx - rad)); x <= Math.min(w - 1, Math.ceil(cx + rad)); x++) {
        const d = Math.hypot(x - cx, y - cy);
        if (d <= rad) {
          const k = Math.pow(1 - d / rad, 2);
          blend(x, y, r, g, b, Math.round(maxA * k));
        }
      }
    }
  };
  const drawLine = (x0, y0, x1, y1, col, thickness = 2) => {
    const steps = Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0), 1) * 2;
    const half = Math.floor(thickness / 2);
    for (let i = 0; i <= steps; i++) {
      const t = i / steps;
      const px = Math.round(x0 + (x1 - x0) * t);
      const py = Math.round(y0 + (y1 - y0) * t);
      fillRect(px - half, py - half, thickness, thickness, col);
    }
  };
  const blitScaled = (img, sx, sy, sw, sh, dx, dy, scaleX, alphaMul = 1, scaleY = scaleX) => {
    const dw = Math.round(sw * scaleX);
    const dh = Math.round(sh * scaleY);
    for (let y = 0; y < dh; y++) {
      const srcY = sy + Math.min(sh - 1, Math.floor(y / scaleY));
      for (let x = 0; x < dw; x++) {
        const srcX = sx + Math.min(sw - 1, Math.floor(x / scaleX));
        const o = (srcY * img.w + srcX) * 4;
        const a = Math.round(img.buf[o + 3] * alphaMul);
        if (a <= 0) continue;
        blend(dx + x, dy + y, img.buf[o], img.buf[o + 1], img.buf[o + 2], a);
      }
    }
  };
  const drawText = (text, x0, y0, col, scale = 2, shadow = true) => {
    const up = String(text).toUpperCase();
    let cx = x0;
    for (const ch of up) {
      const glyph = FONT5X7[ch] ?? FONT5X7[" "];
      for (let row = 0; row < 7; row++) {
        const bits = glyph[row];
        for (let colIdx = 0; colIdx < 5; colIdx++) {
          if ((bits & (1 << (4 - colIdx))) !== 0) {
            if (shadow) {
              fillRect(cx + colIdx * scale + 1, y0 + row * scale + 1, scale, scale, [8, 8, 16, 210]);
            }
            fillRect(cx + colIdx * scale, y0 + row * scale, scale, scale, col);
          }
        }
      }
      cx += 6 * scale;
    }
  };
  const drawStarfield = (seed) => {
    let s = seed >>> 0;
    const next = () => {
      s = (Math.imul(s, 1664525) + 1013904223) >>> 0;
      return s / 0x100000000;
    };
    for (let i = 0; i < 140; i++) {
      const sx = Math.floor(next() * w);
      const sy = Math.floor(next() * h);
      const sz = next() > 0.82 ? 2 : 1;
      const a = 70 + Math.floor(next() * 140);
      const tint = next() > 0.5 ? [250, 232, 164, a] : [164, 224, 255, a];
      fillRect(sx, sy, sz, sz, tint);
    }
  };
  return { w, h, buf, blend, fillRect, fillGradV, strokeRect, drawPanel, drawGlow, drawLine, blitScaled, drawText, drawStarfield };
}

const C = {
  bgTop: [10, 13, 26],
  bgBot: [18, 22, 42],
  panel: [19, 23, 41, 245],
  card: [28, 34, 58, 248],
  deep: [12, 15, 29, 248],
  gold: [214, 172, 74, 255],
  goldBright: [250, 224, 132, 255],
  goldDim: [118, 88, 36, 255],
  cyan: [118, 224, 250, 255],
  crimson: [236, 86, 78, 255],
  emerald: [106, 218, 108, 255],
  text: [244, 240, 228, 255],
  muted: [168, 178, 204, 255],
};

function drawFrameCorners(s, atlas, x, y, w, h) {
  s.blitScaled(atlas, 10 * 32, 0, 32, 32, x + 2, y + 2, 1);
  s.blitScaled(atlas, 11 * 32, 0, 32, 32, x + w - 34, y + 2, 1);
  s.blitScaled(atlas, 12 * 32, 0, 32, 32, x + 2, y + h - 34, 1);
  s.blitScaled(atlas, 13 * 32, 0, 32, 32, x + w - 34, y + h - 34, 1);
}

function loadAssets() {
  const get = (rel) => decodePng(path.join(rootDir, rel));
  return {
    atlas: get("mod/Assets/AstralSheet.png"),
    icon: get("mod/icon.png"),
    flame: get("mod/Content/Items/FlameRuneStaff.png"),
    frost: get("mod/Content/Items/FrostRuneStaff.png"),
    wall: get("mod/Content/Items/WallRuneStaff.png"),
    vine: get("mod/Content/Items/VineRuneStaff.png"),
    rift: get("mod/Content/Items/RiftRuneStaff.png"),
    astrolabe: get("mod/Content/Items/ShatteredAstrolabeItem.png"),
    tableTile: get("mod/Content/Tiles/AstralSandboxTableTile.png"),
    tableItem: get("mod/Content/Items/Placeable/AstralSandboxTableItem.png"),
    accFrost: get("mod/Content/Items/Accessories/FrostMirrorAccessory.png"),
    accPhoenix: get("mod/Content/Items/Accessories/PhoenixAshAccessory.png"),
    accRift: get("mod/Content/Items/Accessories/RiftCompassAccessory.png"),
    accBriar: get("mod/Content/Items/Accessories/BriarCrownAccessory.png"),
    accPrism: get("mod/Content/Items/Accessories/AstralPrismAccessory.png"),
  };
}

// Preview 1: Atlas & All 16 Bespoke Pixel-Art Assets Showcase
function renderPreview01(assets) {
  const s = makeSurface(1280, 720);
  s.fillGradV(0, 0, 1280, 720, C.bgTop, C.bgBot);
  s.drawStarfield(101);
  s.drawGlow(640, 180, 340, [80, 138, 224, 38]);

  s.drawPanel(20, 20, 1240, 680, C.panel, C.gold, 2);
  drawFrameCorners(s, assets.atlas, 20, 20, 1240, 680);

  // Header
  s.blitScaled(assets.icon, 0, 0, 80, 80, 44, 36, 0.75);
  s.drawText("SR-TERRARIA V1.0.0 - BESPOKE PIXEL ART & ASTRALSHEET ATLAS", 118, 44, C.goldBright, 3);
  s.drawText("16 DETERMINISTIC PIXEL-ART PNGS | ZERO STOCK GRAY BOXES | TMODLOADER 1.4.4", 118, 76, C.cyan, 2);

  // Left: AstralSheet 512x256 showcased at 1.45x (742x371)
  s.drawPanel(44, 114, 768, 412, C.deep, C.goldDim, 2);
  s.drawText("MOD/ASSETS/ASTRALSHEET.PNG (512X256 UI & HOLOGRAM ATLAS)", 60, 124, C.goldBright, 2);
  s.blitScaled(assets.atlas, 0, 0, 512, 256, 58, 152, 1.44);

  // Right: Upgraded 5 Staves + Astrolabe + Placeable Table + 5 Accessories
  s.drawPanel(828, 114, 408, 412, C.deep, C.goldDim, 2);
  s.drawText("IN-WORLD ITEMS & RELICS", 844, 124, C.goldBright, 2);
  const items = [
    [assets.flame, "FLAME STAFF"],
    [assets.frost, "FROST STAFF"],
    [assets.wall, "WALL STAFF"],
    [assets.vine, "VINE STAFF"],
    [assets.rift, "RIFT STAFF"],
    [assets.astrolabe, "ASTROLABE"],
    [assets.accFrost, "FROST MIRROR"],
    [assets.accPhoenix, "PHOENIX ASH"],
    [assets.accRift, "RIFT COMPASS"],
    [assets.accBriar, "BRIAR CROWN"],
    [assets.accPrism, "ASTRAL PRISM"],
    [assets.tableItem, "SANDBOX TABLE"],
  ];
  for (let i = 0; i < items.length; i++) {
    const col = i % 3;
    const row = Math.floor(i / 3);
    const ix = 842 + col * 130;
    const iy = 152 + row * 90;
    s.drawPanel(ix, iy, 120, 82, C.card, C.goldDim, 1);
    const img = items[i][0];
    const sc = img.h === 24 ? 2 : 1.75;
    s.blitScaled(img, 0, 0, img.w, img.h, ix + Math.round((120 - img.w * sc) / 2), iy + 6, sc);
    s.drawText(items[i][1], ix + 8, iy + 64, C.text, 1);
  }

  // Bottom strip: Hero portraits & Star Colossus + Hologram callout
  s.drawPanel(44, 540, 1192, 142, C.deep, C.goldDim, 2);
  s.drawText("5 SHATTERED REALMS HEROES + STAR COLOSSUS BOSS + SHATTERED REALMS TREE", 60, 550, C.cyan, 2);
  const heroNames = ["HAKUTO", "SEKIEN", "SHADOW", "AOIRO", "KAIJIN"];
  for (let i = 0; i < 5; i++) {
    const hx = 64 + i * 132;
    s.blitScaled(assets.atlas, i * 48, 160, 48, 48, hx, 578, 1.75);
    s.drawText(heroNames[i], hx + 6, 666, C.goldBright, 1);
  }
  s.blitScaled(assets.atlas, 256, 160, 64, 64, 756, 572, 1.45);
  s.drawText("STAR COLOSSUS", 748, 666, C.crimson, 1);
  s.blitScaled(assets.atlas, 320, 160, 64, 64, 902, 572, 1.45);
  s.drawText("SHATTERED TREE", 888, 666, C.cyan, 1);
  s.blitScaled(assets.tableTile, 0, 0, 54, 36, 1060, 590, 2.4);
  s.drawText("3X2 TILE (54X36)", 1060, 666, C.goldBright, 1);

  return encodePng(1280, 720, s.buf);
}

// Preview 2: Bespoke SpriteBatch Mode 1 Expedition Canvas
function renderPreview02(assets) {
  const s = makeSurface(1280, 720);
  s.fillGradV(0, 0, 1280, 720, [8, 10, 22], [22, 18, 36]);
  s.drawStarfield(202);
  s.drawGlow(460, 320, 280, [224, 96, 48, 40]);

  // Main 1180x660 Astrolabe Canvas centered
  const ox = 50;
  const oy = 30;
  s.drawPanel(ox, oy, 1180, 660, C.panel, C.gold, 3);
  drawFrameCorners(s, assets.atlas, ox, oy, 1180, 660);

  // Top Header Bar
  s.drawPanel(ox + 16, oy + 14, 1148, 52, C.deep, C.goldDim, 1);
  s.blitScaled(assets.atlas, 384, 160, 64, 64, ox + 24, oy + 20, 0.62);
  s.drawText("SHATTERED ASTROLABE", ox + 72, oy + 32, C.goldBright, 2);

  s.drawPanel(ox + 330, oy + 22, 196, 36, [64, 52, 26, 250], C.goldBright, 2);
  s.drawText("STARWAY 1.0", ox + 360, oy + 34, C.goldBright, 2);
  s.drawPanel(ox + 536, oy + 22, 214, 36, C.card, C.goldDim, 1);
  s.drawText("ALCHEMY TRIALS", ox + 556, oy + 34, C.muted, 2);
  s.drawPanel(ox + 760, oy + 22, 170, 36, C.card, C.goldDim, 1);
  s.drawText("CODEX & HUB", ox + 778, oy + 34, C.muted, 2);

  // Live Underworld Biome Pill
  s.drawPanel(ox + 944, oy + 22, 172, 36, [52, 22, 24, 245], C.crimson, 2);
  s.blitScaled(assets.atlas, 10 * 32, 3 * 32, 32, 32, ox + 950, oy + 26, 0.88);
  s.drawText("UNDERWORLD", ox + 984, oy + 34, C.goldBright, 2);

  // Left: 6x6 Elevated 2.5D Tactical Board (68px tiles)
  const bx = ox + 24;
  const by = oy + 80;
  const ts = 68;
  s.drawPanel(bx - 6, by - 6, ts * 6 + 12, ts * 6 + 12, C.deep, C.gold, 2);

  const grid = [
    [0, 9, 0, 1, 0, 8],
    [0, 9, 0, 5, 1, 0],
    [0, 0, 1, 4, 4, 0],
    [0, 0, 6, 2, 0, 0],
    [0, 9, 0, 3, 9, 0],
    [0, 0, 0, 0, 0, 8],
  ];
  const moveHighlights = new Set(["1,0", "2,1", "1,2", "2,2"]);
  for (let y = 0; y < 6; y++) {
    for (let x = 0; x < 6; x++) {
      const cx = bx + x * ts;
      const cy = by + y * ts;
      s.blitScaled(assets.atlas, grid[y][x] * 32, 0, 32, 32, cx, cy, ts / 32);
      if (moveHighlights.has(`${x},${y}`)) {
        s.blitScaled(assets.atlas, 12 * 32, 4 * 32, 32, 32, cx, cy, ts / 32);
      }
    }
  }
  // Hover target reticle on Boss at (4,2)
  s.blitScaled(assets.atlas, 13 * 32, 4 * 32, 32, 32, bx + 4 * ts, by + 2 * ts, ts / 32);

  // Units: Hakuto (1,1 HighGround), Sekien (1,4 HighGround), Shadow (2,3), Boss Star Colossus (4,2), Cinder Warlock (5,4), Frost Wisp (5,1)
  const units = [
    { col: 0, x: 1, y: 1, hp: 38, max: 42, shd: 8, ult: 100, hero: true, badge: 1, lift: -8 },
    { col: 1, x: 1, y: 4, hp: 46, max: 46, shd: 6, ult: 85, hero: true, badge: 6, lift: -8 },
    { col: 2, x: 2, y: 3, hp: 34, max: 38, shd: 4, ult: 60, hero: true, badge: -1, lift: 0 },
    { col: 11, x: 4, y: 2, hp: 64, max: 88, shd: 14, ult: 0, hero: false, badge: 0, lift: 0 },
    { col: 10, x: 5, y: 4, hp: 22, max: 30, shd: 0, ult: 0, hero: false, badge: 5, lift: 0 },
    { col: 6, x: 5, y: 1, hp: 16, max: 16, shd: 3, ult: 0, hero: false, badge: 2, lift: 0 },
  ];
  for (const u of units) {
    const ux = bx + u.x * ts;
    const uy = by + u.y * ts;
    if (u.col === 0) {
      s.blitScaled(assets.atlas, 15 * 32, 4 * 32, 32, 32, ux + 4, uy + 2 + u.lift, 1.85);
    }
    s.blitScaled(assets.atlas, u.col * 32, 32, 32, 32, ux + 8, uy + 4 + u.lift, 1.6);
    // HP bar
    s.fillRect(ux + 6, uy + ts - 14, ts - 12, 8, [10, 10, 18, 235]);
    const fw = Math.round((ts - 14) * (u.hp / u.max));
    s.fillRect(ux + 7, uy + ts - 13, fw, 6, u.hero ? C.emerald : C.crimson);
    if (u.shd > 0) s.fillRect(ux + 6, uy + ts - 18, Math.min(ts - 12, 14 + u.shd * 2), 3, C.cyan);
    if (u.hero) {
      s.fillRect(ux + 6, uy + ts - 5, Math.round((ts - 12) * (u.ult / 100)), 3, C.goldBright);
    }
    if (u.badge >= 0) {
      s.blitScaled(assets.atlas, u.badge * 32, 4 * 32, 32, 32, ux + ts - 22, uy + 2 + u.lift, 0.62);
    }
  }

  // Right Panel: Party HUD + Mini Shattered Realms Tree Constellation + Relics
  const rx = bx + ts * 6 + 20;
  s.drawPanel(rx, by - 6, 710, ts * 6 + 12, C.deep, C.goldDim, 1);

  // Energy & Turn Banner
  s.blitScaled(assets.atlas, 13 * 32, 3 * 32, 32, 32, rx + 14, by + 6, 1.0);
  s.drawText("ENERGY 4/4 | TURN 3 | BOSS: STAR COLOSSUS", rx + 52, by + 14, C.cyan, 2);

  // Left half of Right Panel: Party & Actions
  const pInfo = [
    ["HAKUTO", "HP 38/42 SHD 8", "ULT 100% READY!", 0, true],
    ["SEKIEN", "HP 46/46 SHD 6", "ULT 85% [PHOENIX]", 1, false],
    ["SHADOW", "HP 34/38 SHD 4", "ULT 60%", 2, false],
  ];
  for (let i = 0; i < 3; i++) {
    const py = by + 48 + i * 64;
    s.drawPanel(rx + 14, py, 336, 56, pInfo[i][4] ? [42, 52, 84, 250] : C.card, pInfo[i][4] ? C.goldBright : C.goldDim, pInfo[i][4] ? 2 : 1);
    s.blitScaled(assets.atlas, pInfo[i][3] * 32, 32, 32, 32, rx + 20, py + 6, 1.35);
    s.drawText(`${pInfo[i][0]}  ${pInfo[i][1]}`, rx + 70, py + 10, C.text, 1.5);
    s.drawText(pInfo[i][2], rx + 70, py + 32, pInfo[i][4] ? C.goldBright : C.cyan, 1.5);
  }

  // Action buttons
  s.drawPanel(rx + 14, by + 248, 162, 38, [34, 62, 92, 245], C.cyan, 2);
  s.drawText("MOVE (BFS)", rx + 36, by + 260, C.cyan, 2);
  s.drawPanel(rx + 188, by + 248, 162, 38, [82, 60, 22, 250], C.goldBright, 2);
  s.drawText("ULT 100%!", rx + 214, by + 260, C.goldBright, 2);

  // Active Relics Row
  s.drawText("ACTIVE RELICS (6/12)", rx + 14, by + 300, C.goldBright, 2);
  for (let i = 0; i < 6; i++) {
    s.drawPanel(rx + 14 + i * 54, by + 322, 46, 46, C.card, C.goldDim, 1);
    s.blitScaled(assets.atlas, i * 32, 2 * 32, 32, 32, rx + 21 + i * 54, by + 329, 1);
  }

  // Right half of Right Panel: 10-Node Shattered Realms Tree Constellation Mini-Map!
  s.drawPanel(rx + 366, by + 48, 328, 324, [10, 12, 24, 250], C.goldDim, 1);
  s.drawText("SHATTERED TREE CONSTELLATION", rx + 378, by + 58, C.goldBright, 1.5);
  const nodes = [
    [0, 0, 1, 12, 1], [1, 1, 0, 12, 1], [2, 1, 2, 15, 1],
    [3, 2, 0, 13, 1], [4, 2, 1, 12, 2], [5, 2, 2, 13, 2],
    [6, 3, 0, 14, 2], [7, 3, 1, 13, 1], [8, 3, 2, 14, 2], [9, 4, 1, 14, 1],
  ];
  const edges = [[0, 1], [0, 2], [1, 3], [1, 4], [2, 4], [2, 5], [3, 6], [4, 6], [4, 7], [5, 7], [5, 8], [6, 9], [7, 9], [8, 9]];
  const np = (n) => [rx + 398 + n[1] * 66, by + 116 + n[2] * 92];
  for (const [a, b] of edges) {
    const p0 = np(nodes[a]);
    const p1 = np(nodes[b]);
    s.drawLine(p0[0], p0[1], p1[0], p1[1], b === 9 ? C.goldBright : [88, 112, 168, 190], 2);
  }
  for (const n of nodes) {
    const [nx, ny] = np(n);
    if (n[0] === 9) s.drawGlow(nx, ny, 24, [250, 224, 132, 130]);
    s.blitScaled(assets.atlas, n[3] * 32, n[4] * 32, 32, 32, nx - 16, ny - 16, 1);
  }
  s.drawText("HIGH-GROUND +25% | +35% DESERT", rx + 378, by + 350, C.cyan, 1.5);

  // Bottom Tactical Card Tray (5 gilded tarot cards!)
  const ty = by + ts * 6 + 18;
  s.drawPanel(ox + 18, ty, 1144, 146, C.deep, C.goldDim, 1);
  const cards = [
    ["SOLAR FLARE+", "2E", "DMG 17 + 4 BURN", 0, true, true],
    ["GLACIAL NOVA+", "2E", "DMG 10 + 3 FROST", 1, true, false],
    ["RIFT PULSE", "1E", "DMG 5 + PUSH 2", 4, false, false],
    ["BRIAR SNARE+", "1E", "DMG 8 + 3 PSN + RT", 3, true, false],
    ["STARFALL BEAM", "3E", "DMG 18 AOE + VULN", 4, false, false],
  ];
  for (let i = 0; i < cards.length; i++) {
    const cx = ox + 36 + i * 224;
    const sel = cards[i][5];
    const upg = cards[i][4];
    s.drawPanel(cx, ty + (sel ? 6 : 14), 210, 126, sel ? [48, 56, 92, 252] : C.card, sel ? C.goldBright : (upg ? C.cyan : C.gold), sel ? 3 : 2);
    s.blitScaled(assets.atlas, cards[i][3] * 32, 3 * 32, 32, 32, cx + 10, ty + (sel ? 14 : 22), 1.0);
    s.drawText(cards[i][1], cx + 168, ty + (sel ? 20 : 28), C.cyan, 2);
    s.drawText(cards[i][0], cx + 12, ty + (sel ? 56 : 64), upg ? C.goldBright : C.text, 2);
    s.drawText(cards[i][2], cx + 12, ty + (sel ? 92 : 100), C.muted, 1.5);
  }

  return encodePng(1280, 720, s.buf);
}

// Preview 3: Mode 2 — Elemental Alchemy Trials (8 Stages, 24/24 Stars)
function renderPreview03(assets) {
  const s = makeSurface(1280, 720);
  s.fillGradV(0, 0, 1280, 720, [9, 14, 28], [16, 26, 48]);
  s.drawStarfield(303);
  s.drawGlow(360, 360, 260, [76, 184, 244, 36]);

  const ox = 50;
  const oy = 30;
  s.drawPanel(ox, oy, 1180, 660, C.panel, C.gold, 3);
  drawFrameCorners(s, assets.atlas, ox, oy, 1180, 660);

  // Header
  s.drawPanel(ox + 16, oy + 14, 1148, 52, C.deep, C.goldDim, 1);
  s.blitScaled(assets.atlas, 384, 160, 64, 64, ox + 24, oy + 20, 0.62);
  s.drawText("ELEMENTAL ALCHEMY TRIALS (8 STAGES)", ox + 72, oy + 32, C.goldBright, 2);
  s.drawPanel(ox + 880, oy + 22, 264, 36, [54, 44, 20, 248], C.goldBright, 2);
  s.blitScaled(assets.atlas, 11 * 32, 3 * 32, 32, 32, ox + 888, oy + 24, 0.95);
  s.drawText("TOTAL: 24/24 STARS", ox + 924, oy + 34, C.goldBright, 2);

  // Left: Trial 8 (Shattered Realms Convergence) 6x6 2.5D board (84px tiles!)
  const bx = ox + 30;
  const by = oy + 90;
  const ts = 84;
  s.drawPanel(bx - 6, by - 6, ts * 6 + 12, ts * 6 + 12, C.deep, C.gold, 2);

  const t8 = [
    [0, 0, 0, 0, 0, 0],
    [0, 0, 0, 0, 0, 0],
    [0, 0, 9, 0, 6, 1],
    [0, 0, 0, 0, 0, 0],
    [0, 0, 8, 0, 0, 0],
    [0, 0, 0, 0, 0, 0],
  ];
  for (let y = 0; y < 6; y++) {
    for (let x = 0; x < 6; x++) {
      s.blitScaled(assets.atlas, t8[y][x] * 32, 0, 32, 32, bx + x * ts, by + y * ts, ts / 32);
    }
  }
  // Highlight active target (4,2) Vine detonation!
  s.blitScaled(assets.atlas, 13 * 32, 4 * 32, 32, 32, bx + 4 * ts, by + 2 * ts, ts / 32);

  const tEnemies = [
    { x: 2, y: 2, hp: 12, badge: 14, lift: -10 },
    { x: 4, y: 2, hp: 7, badge: 4, lift: 0 },
    { x: 5, y: 2, hp: 2, badge: -1, lift: 0 },
  ];
  for (const e of tEnemies) {
    const ex = bx + e.x * ts;
    const ey = by + e.y * ts;
    s.blitScaled(assets.atlas, 9 * 32, 32, 32, 32, ex + 12, ey + 6 + e.lift, 1.9);
    s.fillRect(ex + 8, ey + ts - 16, ts - 16, 10, [10, 10, 18, 240]);
    s.fillRect(ex + 10, ey + ts - 14, ts - 20, 6, C.crimson);
    s.drawText(`HP ${e.hp}`, ex + 10, ey + 6 + e.lift, C.goldBright, 2);
    if (e.badge >= 0) s.blitScaled(assets.atlas, e.badge * 32, 4 * 32, 32, 32, ex + ts - 26, ey + 6 + e.lift, 0.72);
  }

  // Right Panel: 8 Trials Grid (all 3/3 gold stars!) + 5 Runes + Compass + Undo/Reset
  const rx = bx + ts * 6 + 26;
  const rw = 594;
  s.drawPanel(rx, by - 6, rw, ts * 6 + 12, C.deep, C.goldDim, 2);
  s.drawText("SELECT TRIAL (ZERO SUB-PAR CHEESE PROVEN BY DFS)", rx + 16, by + 8, C.cyan, 1.5);

  const trialTitles = ["WILDFIRE", "DETONATE", "SHATTER", "STEAM", "TWIN ABYSS", "WALL SLAM", "TRIAD", "CONVERGE"];
  for (let i = 0; i < 8; i++) {
    const col = i % 4;
    const row = Math.floor(i / 4);
    const tx = rx + 16 + col * 142;
    const ty = by + 34 + row * 72;
    const sel = i === 7;
    s.drawPanel(tx, ty, 134, 62, sel ? [56, 48, 26, 250] : C.card, sel ? C.goldBright : C.goldDim, sel ? 2 : 1);
    s.drawText(`T${i + 1} ${trialTitles[i]}`, tx + 8, ty + 8, sel ? C.goldBright : C.text, 1.5);
    for (let st = 0; st < 3; st++) {
      s.blitScaled(assets.atlas, 11 * 32, 3 * 32, 32, 32, tx + 10 + st * 26, ty + 32, 0.78);
    }
  }

  // Trial 8 Detail
  s.drawPanel(rx + 16, by + 188, rw - 32, 68, C.card, C.cyan, 1);
  s.drawText("T8: SHATTERED REALMS CONVERGENCE | PAR 3 | MOVES: 4", rx + 28, by + 200, C.goldBright, 1.5);
  s.drawText("VINE (4,2) -> FLAME (4,2) -> RIFT (2,2) SOUTH", rx + 28, by + 228, C.muted, 1.5);

  // 5 Elemental Runes
  s.drawText("ELEMENTAL RUNES", rx + 16, by + 272, C.goldBright, 2);
  const runeNames = ["FLAME", "FROST", "WALL", "VINE", "RIFT"];
  for (let i = 0; i < 5; i++) {
    const rux = rx + 16 + i * 114;
    const active = i === 0;
    s.drawPanel(rux, by + 298, 106, 56, active ? [68, 36, 26, 250] : C.card, active ? C.goldBright : C.goldDim, active ? 2 : 1);
    s.blitScaled(assets.atlas, i * 32, 3 * 32, 32, 32, rux + 8, by + 310, 1.0);
    s.drawText(runeNames[i], rux + 44, by + 320, active ? C.goldBright : C.text, 1.5);
  }

  // 4-Way Rift Compass
  s.drawText("RIFT DIRECTION COMPASS", rx + 16, by + 374, C.muted, 2);
  for (let d = 0; d < 4; d++) {
    const dx = rx + 310 + d * 64;
    s.drawPanel(dx, by + 364, 52, 46, d === 2 ? [54, 46, 26, 250] : C.card, d === 2 ? C.goldBright : C.goldDim, d === 2 ? 2 : 1);
    s.blitScaled(assets.atlas, (8 + d) * 32, 4 * 32, 32, 32, dx + 10, by + 371, 1.0);
  }

  // Undo & Reset buttons
  s.drawPanel(rx + 16, by + 432, 274, 52, [26, 44, 72, 248], C.cyan, 2);
  s.blitScaled(assets.atlas, 15 * 32, 3 * 32, 32, 32, rx + 28, by + 442, 1.0);
  s.drawText("UNDO MOVE (1)", rx + 72, by + 450, C.cyan, 2);

  s.drawPanel(rx + 304, by + 432, 274, 52, [48, 38, 22, 248], C.goldBright, 2);
  s.drawText("RESET TRIAL", rx + 368, by + 450, C.goldBright, 2);

  return encodePng(1280, 720, s.buf);
}

// Preview 4: In-World Astral Sandbox Table Hologram + 6 Terraria Biomes + 5 Accessories
function renderPreview04(assets) {
  const s = makeSurface(1280, 720);
  // Terraria twilight night sky -> deep obsidian cavern gradient
  s.fillGradV(0, 0, 1280, 440, [10, 14, 34], [24, 34, 68]);
  s.fillGradV(0, 440, 1280, 280, [20, 18, 30], [10, 10, 18]);
  s.drawStarfield(404);

  // Header Banner
  s.drawPanel(28, 22, 1224, 58, C.panel, C.gold, 2);
  s.drawText("IN-WORLD TERRARIA 1.4.4 INTEGRATION: HOLOGRAM TABLE, BIOMES & RELICS", 48, 42, C.goldBright, 2.5);

  // Left Showcase Scene: Placed 3x2 Astral Sandbox Table + PostDraw Floating Holographic Shattered Realms Tree!
  s.drawPanel(28, 98, 560, 426, [12, 16, 36, 235], C.gold, 2);
  s.drawText("ASTRALSANDBOXTABLETILE (3X2) + POSTDRAW HOLOGRAM", 44, 112, C.cyan, 1.5);

  // Draw obsidian stone floor tiles inside the scene
  for (let fx = 0; fx < 10; fx++) {
    s.blitScaled(assets.atlas, 5 * 32, 0, 32, 32, 46 + fx * 52, 444, 52 / 32);
  }
  // Radiant cyan + gold holographic glow above the table
  s.drawGlow(308, 250, 130, [96, 224, 255, 95]);
  s.drawGlow(308, 340, 95, [250, 224, 132, 75]);

  // Draw the 3x2 table tile frames stitched seamlessly at 4x scale (192x128)!
  const tx0 = 212;
  const ty0 = 330;
  for (let row = 0; row < 2; row++) {
    for (let col = 0; col < 3; col++) {
      s.blitScaled(assets.tableTile, col * 18, row * 18, 16, 16, tx0 + col * 64, ty0 + row * 64, 4);
    }
  }
  // Draw PostDraw elliptical glowing aura ring hovering cleanly just above the tabletop + floating holographic Shattered Realms Tree!
  s.blitScaled(assets.atlas, 15 * 32, 0, 32, 32, 224, 306, 5.25, 0.78, 1.55);
  s.blitScaled(assets.atlas, 320, 160, 64, 64, 218, 134, 2.8, 0.94);
  s.drawText("RIGHT-CLICK TABLE TO OPEN ASTROLABE!", 106, 496, C.goldBright, 2);

  // Right Panel: 6 Live Terraria Biome Resonances
  s.drawPanel(606, 98, 646, 426, C.panel, C.goldDim, 2);
  s.drawText("LIVE TERRARIA BIOME RESONANCE (SYNCED FROM MAIN.LOCALPLAYER)", 624, 114, C.goldBright, 1.5);
  const biomes = [
    [0, "FOREST", "+1 TURN-1 ENERGY (SHATTERED TREE HARMONY)", C.emerald],
    [1, "SNOW", "+1 FROST STACK & +3 SHATTER DMG", C.cyan],
    [2, "JUNGLE", "+2 POISON & +3 VINE DETONATION", C.emerald],
    [3, "DESERT", "+35% HIGH-GROUND & +1 FLAME DMG", C.goldBright],
    [4, "CORRUPTION", "+1 RIFT PUSH & +1 VULNERABLE TURN", [204, 146, 255, 255]],
    [5, "UNDERWORLD", "+3 FLAME DMG & +1 WILDFIRE RING", C.crimson],
  ];
  for (let i = 0; i < biomes.length; i++) {
    const by = 144 + i * 60;
    s.drawPanel(622, by, 614, 52, C.card, i === 5 ? C.crimson : C.goldDim, i === 5 ? 2 : 1);
    s.blitScaled(assets.atlas, (5 + biomes[i][0]) * 32, 3 * 32, 32, 32, 632, by + 6, 1.25);
    s.drawText(biomes[i][1], 684, by + 10, biomes[i][3], 2);
    s.drawText(biomes[i][2], 684, by + 32, C.text, 1.5);
  }

  // Bottom Showcase: 5 Craftable Elemental Accessory Relics
  s.drawPanel(28, 540, 1224, 158, C.panel, C.gold, 2);
  s.drawText("5 CRAFTABLE ELEMENTAL ACCESSORY RELICS (EQUIPACCESSORY + SERVER-SAFE MP SYNC)", 48, 552, C.goldBright, 2);
  const accs = [
    [assets.accFrost, "FROST MIRROR", "+4 DEF & CRYO WARD"],
    [assets.accPhoenix, "PHOENIX ASH", "LOW-HP EMBER BURST"],
    [assets.accRift, "RIFT COMPASS", "+14% SPD & NO KB"],
    [assets.accBriar, "BRIAR CROWN", "+3 REGEN & 35% THORN"],
    [assets.accPrism, "ASTRAL PRISM", "+40 MANA & +8% MAGIC"],
  ];
  for (let i = 0; i < accs.length; i++) {
    const ax = 48 + i * 240;
    s.drawPanel(ax, 582, 226, 102, C.card, C.goldDim, 1);
    s.blitScaled(accs[i][0], 0, 0, 32, 32, ax + 10, 598, 2.0);
    s.drawText(accs[i][1], ax + 82, 604, C.goldBright, 1.5);
    s.drawText(accs[i][2], ax + 82, 636, C.cyan, 1.0);
  }

  return encodePng(1280, 720, s.buf);
}

const outDir = parseOutDir(process.argv);
fs.mkdirSync(outDir, { recursive: true });
const assets = loadAssets();

const previews = [
  ["01-atlas-and-items.png", renderPreview01(assets)],
  ["02-expedition-canvas.png", renderPreview02(assets)],
  ["03-alchemy-trials.png", renderPreview03(assets)],
  ["04-table-hologram-and-biomes.png", renderPreview04(assets)],
];

for (const [name, bytes] of previews) {
  const dest = path.join(outDir, name);
  fs.writeFileSync(dest, bytes);
  console.log(`[PREVIEW] ${name} (${bytes.length} bytes, 1280x720)`);
}
