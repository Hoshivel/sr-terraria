#!/usr/bin/env node
// Deterministic zero-dependency pixel-art PNG generator for sr-terraria v1.0.0 assets.
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(__dirname, "..");
const checkMode = process.argv.includes("--check");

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

export function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) {
    c = (CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8)) >>> 0;
  }
  return (c ^ 0xffffffff) >>> 0;
}

function pngChunk(type, data) {
  const typeBuf = Buffer.from(type, "ascii");
  const lenBuf = Buffer.alloc(4);
  lenBuf.writeUInt32BE(data.length, 0);
  const crcBuf = Buffer.alloc(4);
  crcBuf.writeUInt32BE(crc32(Buffer.concat([typeBuf, data])), 0);
  return Buffer.concat([lenBuf, typeBuf, data, crcBuf]);
}

export function encodePng(width, height, rgba) {
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // RGBA
  ihdr[10] = 0;
  ihdr[11] = 0;
  ihdr[12] = 0;

  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y++) {
    raw[y * (stride + 1)] = 0;
    rgba.copy(raw, y * (stride + 1) + 1, y * stride, (y + 1) * stride);
  }

  const compressed = zlib.deflateSync(raw, { level: 9 });
  return Buffer.concat([
    sig,
    pngChunk("IHDR", ihdr),
    pngChunk("IDAT", compressed),
    pngChunk("IEND", Buffer.alloc(0)),
  ]);
}

// Celestial Atlas + Terraria-authentic color ramps.
const PAL = {
  ink: [16, 13, 24, 255],
  obsidianDk: [22, 24, 40, 255],
  obsidianMid: [38, 42, 66, 255],
  obsidianLt: [62, 68, 98, 255],
  goldDk: [148, 106, 38, 255],
  goldMid: [214, 172, 74, 255],
  goldLt: [250, 224, 132, 255],
  goldWhite: [255, 248, 212, 255],
  white: [255, 255, 255, 255],
  flameDk: [168, 34, 20, 255],
  flameMid: [238, 88, 34, 255],
  flameLt: [255, 176, 56, 255],
  flameCore: [255, 240, 152, 255],
  frostDk: [34, 96, 158, 255],
  frostMid: [76, 184, 244, 255],
  frostLt: [176, 236, 255, 255],
  frostCore: [242, 252, 255, 255],
  vineDk: [28, 94, 44, 255],
  vineMid: [66, 168, 68, 255],
  vineLt: [146, 232, 114, 255],
  riftDk: [74, 34, 136, 255],
  riftMid: [152, 76, 232, 255],
  riftLt: [218, 164, 255, 255],
  stoneDk: [66, 68, 82, 255],
  stoneMid: [112, 116, 134, 255],
  stoneLt: [168, 174, 194, 255],
  woodDk: [78, 44, 28, 255],
  woodMid: [128, 76, 46, 255],
  woodLt: [172, 112, 70, 255],
  skin: [246, 214, 190, 255],
  skinShd: [212, 168, 146, 255],
};

function createCanvas(w, h) {
  const buf = Buffer.alloc(w * h * 4);
  const get = (x, y) => {
    const ix = Math.round(x);
    const iy = Math.round(y);
    if (ix < 0 || ix >= w || iy < 0 || iy >= h) return [0, 0, 0, 0];
    const o = (iy * w + ix) * 4;
    return [buf[o], buf[o + 1], buf[o + 2], buf[o + 3]];
  };
  const set = (x, y, col) => {
    const ix = Math.round(x);
    const iy = Math.round(y);
    if (ix < 0 || ix >= w || iy < 0 || iy >= h) return;
    const o = (iy * w + ix) * 4;
    buf[o] = col[0];
    buf[o + 1] = col[1];
    buf[o + 2] = col[2];
    buf[o + 3] = col[3] ?? 255;
  };
  const blend = (x, y, col) => {
    const ix = Math.round(x);
    const iy = Math.round(y);
    if (ix < 0 || ix >= w || iy < 0 || iy >= h) return;
    const a = col[3] ?? 255;
    if (a <= 0) return;
    const o = (iy * w + ix) * 4;
    const srcA = a / 255;
    const dstA = buf[o + 3] / 255;
    const outA = srcA + dstA * (1 - srcA);
    if (outA <= 0) return;
    buf[o] = Math.round((col[0] * srcA + buf[o] * dstA * (1 - srcA)) / outA);
    buf[o + 1] = Math.round((col[1] * srcA + buf[o + 1] * dstA * (1 - srcA)) / outA);
    buf[o + 2] = Math.round((col[2] * srcA + buf[o + 2] * dstA * (1 - srcA)) / outA);
    buf[o + 3] = Math.round(outA * 255);
  };
  const fillRect = (x0, y0, rw, rh, col, useBlend = false) => {
    const fn = useBlend ? blend : set;
    for (let y = y0; y < y0 + rh; y++) {
      for (let x = x0; x < x0 + rw; x++) {
        fn(x, y, col);
      }
    }
  };
  const fillCircle = (cx, cy, rad, col, useBlend = false) => {
    const fn = useBlend ? blend : set;
    const r2 = rad * rad;
    for (let y = Math.floor(cy - rad); y <= Math.ceil(cy + rad); y++) {
      for (let x = Math.floor(cx - rad); x <= Math.ceil(cx + rad); x++) {
        const dx = x - cx;
        const dy = y - cy;
        if (dx * dx + dy * dy <= r2) fn(x, y, col);
      }
    }
  };
  const fillEllipse = (cx, cy, rx, ry, col, useBlend = false) => {
    const fn = useBlend ? blend : set;
    for (let y = Math.floor(cy - ry); y <= Math.ceil(cy + ry); y++) {
      for (let x = Math.floor(cx - rx); x <= Math.ceil(cx + rx); x++) {
        const nx = (x - cx) / rx;
        const ny = (y - cy) / ry;
        if (nx * nx + ny * ny <= 1) fn(x, y, col);
      }
    }
  };
  const fillDiamond = (cx, cy, rx, ry, col, useBlend = false) => {
    const fn = useBlend ? blend : set;
    for (let y = Math.floor(cy - ry); y <= Math.ceil(cy + ry); y++) {
      for (let x = Math.floor(cx - rx); x <= Math.ceil(cx + rx); x++) {
        if (Math.abs(x - cx) / rx + Math.abs(y - cy) / ry <= 1.0) fn(x, y, col);
      }
    }
  };
  const drawRing = (cx, cy, rOuter, rInner, col, useBlend = false) => {
    const fn = useBlend ? blend : set;
    for (let y = Math.floor(cy - rOuter); y <= Math.ceil(cy + rOuter); y++) {
      for (let x = Math.floor(cx - rOuter); x <= Math.ceil(cx + rOuter); x++) {
        const d = Math.hypot(x - cx, y - cy);
        if (d <= rOuter && d >= rInner) fn(x, y, col);
      }
    }
  };
  const drawLine = (x0, y0, x1, y1, col, thickness = 1, useBlend = false) => {
    const fn = useBlend ? blend : set;
    const steps = Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0), 1) * 3;
    for (let i = 0; i <= steps; i++) {
      const t = i / steps;
      const px = x0 + (x1 - x0) * t;
      const py = y0 + (y1 - y0) * t;
      if (thickness <= 1) {
        fn(px, py, col);
      } else {
        fillCircle(px, py, thickness * 0.5, col, useBlend);
      }
    }
  };
  const addOutline = (outlineCol = PAL.ink, alphaThreshold = 140) => {
    const copy = Buffer.from(buf);
    const hasSolid = (x, y) => {
      if (x < 0 || x >= w || y < 0 || y >= h) return false;
      return copy[(y * w + x) * 4 + 3] >= alphaThreshold;
    };
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (hasSolid(x, y)) continue;
        if (hasSolid(x - 1, y) || hasSolid(x + 1, y) || hasSolid(x, y - 1) || hasSolid(x, y + 1)) {
          set(x, y, outlineCol);
        }
      }
    }
  };
  const blit = (src, dx, dy, sx = 0, sy = 0, sw = src.w, sh = src.h, useBlend = true) => {
    for (let y = 0; y < sh; y++) {
      for (let x = 0; x < sw; x++) {
        const col = src.get(sx + x, sy + y);
        if (col[3] === 0) continue;
        if (useBlend) blend(dx + x, dy + y, col);
        else set(dx + x, dy + y, col);
      }
    }
  };
  return { w, h, buf, get, set, blend, fillRect, fillCircle, fillEllipse, fillDiamond, drawRing, drawLine, addOutline, blit };
}

function drawTreeSilhouette(c, cx, cy, scale, trunkCol, canopyDk, canopyMid, canopyLt) {
  const s = scale;
  // Roots & trunk
  c.drawLine(cx, cy + 8 * s, cx, cy - 3 * s, trunkCol, Math.max(1.2, 2.2 * s));
  c.drawLine(cx - 5 * s, cy + 10 * s, cx, cy + 6 * s, trunkCol, Math.max(1, 1.4 * s));
  c.drawLine(cx + 5 * s, cy + 10 * s, cx, cy + 6 * s, trunkCol, Math.max(1, 1.4 * s));
  // Branches
  c.drawLine(cx, cy, cx - 6 * s, cy - 5 * s, trunkCol, Math.max(1, 1.2 * s));
  c.drawLine(cx, cy, cx + 6 * s, cy - 5 * s, trunkCol, Math.max(1, 1.2 * s));
  // Layered celestial canopy clusters
  c.fillCircle(cx, cy - 7 * s, 6.2 * s, canopyDk);
  c.fillCircle(cx - 5.5 * s, cy - 4 * s, 4.5 * s, canopyDk);
  c.fillCircle(cx + 5.5 * s, cy - 4 * s, 4.5 * s, canopyDk);
  c.fillCircle(cx, cy - 7.5 * s, 4.6 * s, canopyMid);
  c.fillCircle(cx - 5 * s, cy - 4.5 * s, 3.2 * s, canopyMid);
  c.fillCircle(cx + 5 * s, cy - 4.5 * s, 3.2 * s, canopyMid);
  c.fillCircle(cx - 1 * s, cy - 9 * s, 2.4 * s, canopyLt);
  c.fillCircle(cx + 3 * s, cy - 6.5 * s, 1.6 * s, canopyLt);
  c.set(cx, cy - 10 * s, PAL.white);
}

// ---------- 1. Upgraded Mod Icons (80x80 & 30x30) ----------
function drawAstrolabeIcon(size) {
  const c = createCanvas(size, size);
  const cx = (size - 1) / 2;
  const cy = (size - 1) / 2;
  const s = size / 80;

  // Deep obsidian celestial medallion with multi-shade gold rim.
  c.fillCircle(cx, cy, 38 * s, PAL.ink);
  c.fillCircle(cx, cy, 36.5 * s, [14, 18, 34, 255]);
  // Starfield nebula inner gradient
  c.fillCircle(cx, cy, 31 * s, [22, 28, 52, 255]);
  c.fillCircle(cx - 5 * s, cy - 6 * s, 18 * s, [34, 46, 84, 140], true);
  c.fillCircle(cx + 8 * s, cy + 7 * s, 15 * s, [62, 42, 92, 110], true);

  // Outer gilded ring with specular top-left highlight
  c.drawRing(cx, cy, 37 * s, 33.5 * s, PAL.goldDk);
  c.drawRing(cx, cy, 36.2 * s, 34.4 * s, PAL.goldMid);
  c.drawRing(cx, cy, 27.5 * s, 25.4 * s, [96, 134, 198, 220]);
  c.drawRing(cx, cy, 20.5 * s, 18.8 * s, PAL.goldMid);

  // Delicate astrolabe meridian crosshairs
  c.drawLine(cx - 26 * s, cy, cx + 26 * s, cy, [214, 172, 74, 160], Math.max(1, 1.4 * s), true);
  c.drawLine(cx, cy - 26 * s, cx, cy + 26 * s, [214, 172, 74, 160], Math.max(1, 1.4 * s), true);

  // Miniature golden Shattered Realms Tree emblem in the center!
  drawTreeSilhouette(c, cx, cy + 2 * s, 1.25 * s, PAL.goldDk, [64, 144, 176, 255], [136, 222, 240, 255], PAL.goldLt);

  // 5 faceted elemental gems set in gold bezels around the ring
  const gems = [
    [PAL.flameDk, PAL.flameMid, PAL.flameCore],
    [PAL.frostDk, PAL.frostMid, PAL.frostCore],
    [PAL.stoneDk, PAL.stoneLt, PAL.white],
    [PAL.vineDk, PAL.vineMid, PAL.vineLt],
    [PAL.riftDk, PAL.riftMid, PAL.riftLt],
  ];
  const rGem = 28.5 * s;
  for (let i = 0; i < 5; i++) {
    const ang = -Math.PI / 2 + (i * Math.PI * 2) / 5;
    const gx = cx + Math.cos(ang) * rGem;
    const gy = cy + Math.sin(ang) * rGem;
    c.fillCircle(gx, gy, Math.max(1.8, 5.8 * s), PAL.ink);
    c.fillCircle(gx, gy, Math.max(1.5, 4.9 * s), PAL.goldMid);
    c.fillCircle(gx, gy, Math.max(1.2, 3.8 * s), gems[i][0]);
    c.fillCircle(gx - 0.5 * s, gy - 0.5 * s, Math.max(1, 2.7 * s), gems[i][1]);
    c.fillCircle(gx - 1.1 * s, gy - 1.1 * s, Math.max(0.7, 1.2 * s), gems[i][2]);
  }

  // Crisp cardinal diamond stars on the rim
  for (let i = 0; i < 4; i++) {
    const ang = (i * Math.PI) / 2 + Math.PI / 4;
    const sx = cx + Math.cos(ang) * 35.2 * s;
    const sy = cy + Math.sin(ang) * 35.2 * s;
    c.fillDiamond(sx, sy, Math.max(1, 2.2 * s), Math.max(1, 2.2 * s), PAL.goldWhite);
  }

  return encodePng(size, size, c.buf);
}

// ---------- 2. Upgraded Elemental Rune Staves (32x32) ----------
function drawRuneStaff(ramp, shaftRamp, accentKind) {
  const c = createCanvas(32, 32);

  // Diagonal shaft with 3-tone shading (shadow -> mid -> highlight)
  c.drawLine(5, 27, 20, 12, shaftRamp[0], 3.0);
  c.drawLine(5, 26, 19, 12, shaftRamp[1], 1.8);
  c.drawLine(6, 25, 19, 12, shaftRamp[2], 0.9);

  // Gilded spiral wrappings along the shaft
  for (const [wx, wy] of [[9, 23], [13, 19], [17, 15]]) {
    c.set(wx, wy, PAL.goldDk);
    c.set(wx + 1, wy - 1, PAL.goldMid);
    c.set(wx, wy - 1, PAL.goldLt);
  }

  // Ornate gilded pommel at bottom-left
  c.fillDiamond(4, 27, 2.5, 2.5, PAL.goldDk);
  c.fillDiamond(4, 26.5, 1.6, 1.6, PAL.goldLt);
  c.set(3, 26, PAL.white);

  // Sculpted cradle / socket around (22, 9)
  c.drawRing(22, 9, 6.2, 4.4, PAL.goldDk);
  c.drawRing(21.7, 8.7, 5.5, 4.3, PAL.goldMid);
  c.set(18, 6, PAL.goldLt);
  c.set(25, 12, PAL.goldDk);

  // Layered faceted elemental crystal core
  c.fillCircle(22, 9, 4.4, ramp[0]);
  c.fillCircle(21.5, 8.5, 3.2, ramp[1]);
  c.fillCircle(20.8, 7.8, 1.8, ramp[2]);
  c.set(20, 7, PAL.white);

  // Distinct Terraria-quality finial silhouettes per element
  if (accentKind === "flame") {
    // Blazing twin dragon prongs + dancing flame plume
    c.drawLine(17, 6, 15, 2, PAL.goldMid, 1.2);
    c.drawLine(25, 13, 29, 15, PAL.goldMid, 1.2);
    c.fillCircle(25, 4, 2.4, ramp[0]);
    c.fillCircle(25, 3.5, 1.5, ramp[1]);
    c.set(26, 2, ramp[2]);
    c.set(28, 5, ramp[1]);
    c.set(20, 2, ramp[2]);
  } else if (accentKind === "frost") {
    // Crystalline glacier spire + 6-point snowflake tines
    c.drawLine(22, 1, 22, 17, ramp[2], 1.1);
    c.drawLine(14, 9, 30, 9, ramp[2], 1.1);
    c.drawLine(17, 4, 27, 14, ramp[1], 1.0);
    c.fillDiamond(22, 2, 1.5, 2.2, PAL.white);
    c.fillDiamond(29, 9, 2.0, 1.5, ramp[2]);
  } else if (accentKind === "wall") {
    // Fortified obsidian keystone crown + hovering rune monolith blocks
    c.fillRect(18, 2, 8, 3, PAL.stoneLt);
    c.fillRect(19, 3, 6, 2, PAL.goldMid);
    c.fillRect(16, 13, 10, 3, PAL.stoneMid);
    c.fillRect(26, 5, 3, 6, PAL.stoneLt);
    c.set(27, 6, PAL.goldLt);
  } else if (accentKind === "vine") {
    // Coiled elderwood thorns + sprouting emerald leaves
    c.drawLine(11, 21, 15, 24, PAL.vineMid, 1.3);
    c.drawLine(15, 16, 12, 12, PAL.vineMid, 1.3);
    c.fillEllipse(26, 4, 2.5, 1.5, PAL.vineMid);
    c.set(26, 3, PAL.vineLt);
    c.fillEllipse(18, 3, 2.2, 1.3, PAL.vineLt);
    c.set(28, 9, PAL.goldLt);
  } else if (accentKind === "rift") {
    // Tilted orbital singularity ring + dimensional spark
    c.drawRing(22, 9, 8.2, 7.0, ramp[1]);
    c.set(29, 4, PAL.white);
    c.set(28, 5, ramp[2]);
    c.set(15, 13, ramp[2]);
    c.set(23, 1, PAL.goldLt);
  }

  // Crisp Terraria 1px dark ink outline around the entire sprite
  c.addOutline(PAL.ink);
  return encodePng(32, 32, c.buf);
}

// ---------- 3. Upgraded Shattered Astrolabe Handheld Item (32x32) ----------
function drawAstrolabeItem() {
  const c = createCanvas(32, 32);
  const cx = 15.5;
  const cy = 16.0;

  // Top suspension ring
  c.drawRing(cx, 3.5, 2.6, 1.2, PAL.goldMid);
  c.set(15, 2, PAL.goldWhite);

  // Main obsidian disc & layered gold bezel
  c.fillCircle(cx, cy, 12.2, [18, 22, 42, 255]);
  c.fillCircle(cx - 2, cy - 2, 7.5, [34, 44, 78, 170], true);
  c.drawRing(cx, cy, 12.5, 10.4, PAL.goldDk);
  c.drawRing(cx, cy, 11.8, 10.8, PAL.goldMid);
  c.drawRing(cx, cy, 7.6, 6.4, [118, 168, 232, 230]);

  // Crosshair & mini glowing core
  c.drawLine(cx - 9, cy, cx + 9, cy, PAL.goldMid, 1);
  c.drawLine(cx, cy - 9, cx, cy + 9, PAL.goldMid, 1);
  c.fillDiamond(cx, cy, 3.6, 3.6, PAL.goldLt);
  c.fillCircle(cx, cy, 1.6, PAL.white);

  // 4 cardinal elemental inlays
  c.fillCircle(15.5, 5.5, 1.5, PAL.flameMid);
  c.fillCircle(26.0, 16.0, 1.5, PAL.frostMid);
  c.fillCircle(15.5, 26.5, 1.5, PAL.vineMid);
  c.fillCircle(5.0, 16.0, 1.5, PAL.riftMid);

  c.addOutline(PAL.ink);
  return encodePng(32, 32, c.buf);
}

// ---------- 4. NEW Placeable Astral Sandbox Table (54x36 tile sheet + 32x24 item) ----------
function drawAstralSandboxTableCore() {
  // Seamless 48x32 pixel art for the 3x2 ornate obsidian & gold Astral Sandbox Table.
  const c = createCanvas(48, 32);

  // Tabletop obsidian slab (y = 5..12)
  c.fillRect(2, 6, 44, 7, PAL.obsidianDk);
  c.fillRect(3, 5, 42, 3, PAL.obsidianMid);
  c.fillRect(4, 5, 40, 1, PAL.obsidianLt);
  // Gilded tabletop bezel
  c.fillRect(2, 8, 44, 2, PAL.goldDk);
  c.fillRect(3, 8, 42, 1, PAL.goldMid);
  c.fillRect(5, 8, 38, 1, PAL.goldLt);

  // Glowing inlaid celestial astrolabe map across top surface
  c.fillRect(10, 6, 28, 2, [58, 152, 206, 255]);
  c.fillRect(16, 6, 16, 1, [146, 232, 255, 255]);
  c.fillRect(22, 5, 4, 2, PAL.goldWhite);

  // Carved apron under tabletop with 5 elemental rune gems (y = 12..17)
  c.fillRect(5, 12, 38, 5, PAL.obsidianMid);
  c.fillRect(6, 15, 36, 2, PAL.obsidianDk);
  c.fillRect(5, 16, 38, 1, PAL.goldDk);
  const gemCols = [PAL.flameMid, PAL.frostMid, PAL.goldLt, PAL.vineMid, PAL.riftMid];
  for (let i = 0; i < 5; i++) {
    const gx = 10 + i * 7;
    c.fillRect(gx - 1, 13, 3, 2, PAL.goldDk);
    c.set(gx, 13, gemCols[i]);
    c.set(gx, 14, PAL.white);
  }

  // Ornate twin arched obsidian legs + central gilded astrolabe pedestal (y = 17..30)
  // Left leg
  c.fillRect(5, 17, 6, 13, PAL.obsidianDk);
  c.fillRect(6, 17, 4, 12, PAL.obsidianMid);
  c.fillRect(6, 27, 5, 3, PAL.goldDk);
  c.fillRect(6, 27, 4, 1, PAL.goldMid);
  // Right leg
  c.fillRect(37, 17, 6, 13, PAL.obsidianDk);
  c.fillRect(38, 17, 4, 12, PAL.obsidianMid);
  c.fillRect(37, 27, 5, 3, PAL.goldDk);
  c.fillRect(38, 27, 4, 1, PAL.goldMid);

  // Center celestial ring support under the table
  c.fillRect(19, 17, 10, 12, PAL.obsidianDk);
  c.drawRing(23.5, 23, 5.2, 3.6, PAL.goldMid);
  c.fillDiamond(23.5, 23, 2.2, 2.2, [112, 224, 248, 255]);
  c.set(23, 22, PAL.white);
  // Lower gold crossbar
  c.fillRect(11, 26, 26, 2, PAL.goldDk);
  c.fillRect(12, 26, 24, 1, PAL.goldMid);

  // Small gilded scroll finials on top corners
  c.fillRect(2, 4, 3, 2, PAL.goldMid);
  c.set(3, 4, PAL.goldWhite);
  c.fillRect(43, 4, 3, 2, PAL.goldMid);
  c.set(44, 4, PAL.goldWhite);

  c.addOutline(PAL.ink);
  return c;
}

function drawAstralSandboxTableTileSheet() {
  // Exact 54x36 tModLoader 3x2 sheet: 18px pitch (16px frame + 2px transparent gutter).
  const core = drawAstralSandboxTableCore();
  const sheet = createCanvas(54, 36);
  for (let row = 0; row < 2; row++) {
    for (let col = 0; col < 3; col++) {
      sheet.blit(core, col * 18, row * 18, col * 16, row * 16, 16, 16, false);
    }
  }
  return encodePng(54, 36, sheet.buf);
}

function drawAstralSandboxTableItem() {
  const c = createCanvas(32, 24);
  // Mini hologram spark floating above the tabletop
  drawTreeSilhouette(c, 15.5, 5.5, 0.42, PAL.goldMid, [64, 178, 212, 255], [146, 238, 255, 255], PAL.white);
  // Compact ornate 32x24 table silhouette
  c.fillRect(3, 10, 26, 4, PAL.obsidianMid);
  c.fillRect(3, 12, 26, 2, PAL.goldMid);
  c.fillRect(5, 11, 22, 1, [120, 224, 248, 255]);
  c.fillRect(5, 14, 22, 3, PAL.obsidianDk);
  // 3 tiny gems on apron
  c.set(10, 15, PAL.flameMid);
  c.set(16, 15, PAL.frostMid);
  c.set(22, 15, PAL.vineMid);
  // Legs + ring
  c.fillRect(5, 17, 4, 6, PAL.obsidianMid);
  c.fillRect(23, 17, 4, 6, PAL.obsidianMid);
  c.fillRect(5, 21, 4, 2, PAL.goldMid);
  c.fillRect(23, 21, 4, 2, PAL.goldMid);
  c.drawRing(15.5, 19.5, 3.0, 1.8, PAL.goldMid);
  c.set(15, 19, PAL.frostLt);
  c.addOutline(PAL.ink);
  return encodePng(32, 24, c.buf);
}

// ---------- 5. NEW 5 Elemental Accessory Relics (32x32) ----------
function drawAccessorySprite(kind) {
  const c = createCanvas(32, 32);
  if (kind === "frost_mirror") {
    // Ornate silver-gold handle + oval glacial mirror
    c.drawLine(16, 20, 16, 29, PAL.goldDk, 3.2);
    c.drawLine(15.5, 20, 15.5, 28, PAL.goldLt, 1.4);
    c.fillDiamond(16, 29, 2.2, 2.0, PAL.frostMid);
    c.fillEllipse(16, 12.5, 9.2, 10.2, PAL.goldDk);
    c.fillEllipse(16, 12.5, 8.2, 9.2, PAL.goldMid);
    c.fillEllipse(16, 12.5, 6.4, 7.6, PAL.frostDk);
    c.fillEllipse(15.5, 12, 5.4, 6.4, PAL.frostMid);
    c.drawLine(12, 9, 17, 14, PAL.frostLt, 1.5);
    c.drawLine(14, 7, 19, 12, PAL.white, 1.0);
    c.fillDiamond(16, 2.5, 2.0, 2.0, PAL.frostCore);
  } else if (kind === "phoenix_ash") {
    // Blazing winged golden urn/pendant with rebirth ember core
    c.fillEllipse(8, 13, 5.5, 3.2, PAL.flameMid);
    c.fillEllipse(24, 13, 5.5, 3.2, PAL.flameMid);
    c.fillEllipse(7, 11, 4.0, 2.0, PAL.flameLt);
    c.fillEllipse(25, 11, 4.0, 2.0, PAL.flameLt);
    c.fillCircle(16, 17, 7.5, PAL.goldDk);
    c.fillCircle(16, 16.5, 6.2, PAL.goldMid);
    c.fillCircle(16, 17, 4.5, PAL.flameDk);
    c.fillCircle(16, 16.5, 3.2, PAL.flameMid);
    c.fillCircle(15.5, 15.5, 1.8, PAL.flameCore);
    c.fillDiamond(16, 7.5, 3.0, 5.0, PAL.flameLt);
    c.fillDiamond(16, 8.5, 1.6, 3.0, PAL.white);
  } else if (kind === "rift_compass") {
    // Dimensional gold-obsidian compass rose with glowing void needle
    c.fillCircle(16, 16, 11.5, PAL.goldDk);
    c.fillCircle(16, 16, 10.2, PAL.goldMid);
    c.fillCircle(16, 16, 8.4, PAL.obsidianDk);
    c.drawRing(16, 16, 7.4, 6.4, PAL.riftMid);
    // Cardinal spikes
    c.fillDiamond(16, 4, 2.0, 3.5, PAL.goldLt);
    c.fillDiamond(16, 28, 2.0, 3.5, PAL.goldLt);
    c.fillDiamond(4, 16, 3.5, 2.0, PAL.goldLt);
    c.fillDiamond(28, 16, 3.5, 2.0, PAL.goldLt);
    // Diagonal rift needle
    c.drawLine(10, 22, 22, 10, PAL.riftLt, 2.0);
    c.fillCircle(21, 11, 2.0, PAL.white);
    c.fillCircle(16, 16, 2.2, PAL.goldWhite);
  } else if (kind === "briar_crown") {
    // Intertwined emerald thorn diadem with glowing golden buds
    c.drawRing(16, 18, 10.5, 7.5, PAL.vineDk);
    c.drawRing(16, 17.5, 9.8, 7.8, PAL.vineMid);
    // Crown spires
    c.drawLine(7, 15, 5, 7, PAL.vineMid, 2.2);
    c.drawLine(16, 11, 16, 4, PAL.vineLt, 2.4);
    c.drawLine(25, 15, 27, 7, PAL.vineMid, 2.2);
    c.drawLine(11, 12, 10, 6, PAL.vineDk, 1.8);
    c.drawLine(21, 12, 22, 6, PAL.vineDk, 1.8);
    // Golden dew-gems
    c.fillDiamond(16, 5, 2.2, 2.6, PAL.goldLt);
    c.set(16, 4, PAL.white);
    c.fillCircle(6, 8, 1.6, PAL.goldMid);
    c.fillCircle(26, 8, 1.6, PAL.goldMid);
    c.fillCircle(16, 24, 2.0, PAL.vineLt);
  } else if (kind === "astral_prism") {
    // Floating multi-faceted celestial prism framed by gold rings
    c.drawRing(16, 16, 12.2, 10.8, PAL.goldMid);
    c.drawRing(16, 16, 10.6, 9.8, PAL.goldDk);
    c.fillDiamond(16, 16, 7.5, 10.5, PAL.frostDk);
    c.fillDiamond(15, 15, 5.5, 8.2, PAL.frostMid);
    c.fillDiamond(14.5, 14, 3.2, 5.0, PAL.riftLt);
    c.fillDiamond(15, 13.5, 1.8, 3.0, PAL.white);
    // Refracted elemental sparks around ring
    c.fillCircle(6, 9, 1.5, PAL.flameMid);
    c.fillCircle(26, 9, 1.5, PAL.frostLt);
    c.fillCircle(6, 23, 1.5, PAL.vineLt);
    c.fillCircle(26, 23, 1.5, PAL.riftLt);
  }
  c.addOutline(PAL.ink);
  return encodePng(32, 32, c.buf);
}

// ---------- 6. Master 512x256 UI & Hologram Atlas (mod/Assets/AstralSheet.png) ----------
function drawElevatedTile(topDk, topMid, topLt, sideDk, sideMid, kind, extraLift = 0) {
  const c = createCanvas(32, 32);
  const topY = 5 - extraLift;
  const topH = 20;
  const sideY = topY + topH;
  const sideH = 5 + extraLift;

  // Extruded front skirt for crisp 2.5D depth
  c.fillRect(2, sideY, 28, sideH, sideDk);
  c.fillRect(3, sideY, 26, Math.max(1, sideH - 2), sideMid);
  // Top face
  c.fillRect(2, topY, 28, topH, topDk);
  c.fillRect(3, topY + 1, 26, topH - 2, topMid);
  c.fillRect(4, topY + 1, 24, 2, topLt);

  // Subtle tile-specific pixel textures
  if (kind === "empty") {
    c.fillRect(6, topY + 5, 20, 10, [30, 34, 56, 255]);
    c.set(5, topY + 3, PAL.goldDk);
    c.set(26, topY + 3, PAL.goldDk);
    c.set(5, topY + 16, PAL.goldDk);
    c.set(26, topY + 16, PAL.goldDk);
  } else if (kind === "grass") {
    for (const [gx, gy] of [[7, 9], [12, 13], [19, 8], [23, 15], [15, 18], [9, 17]]) {
      c.set(gx, gy, PAL.vineLt);
      c.set(gx, gy - 1, PAL.vineLt);
      c.set(gx + 1, gy, PAL.vineDk);
    }
  } else if (kind === "water") {
    for (let wy = topY + 4; wy < topY + topH - 2; wy += 4) {
      c.fillRect(6 + ((wy * 3) % 5), wy, 8, 1, PAL.frostLt);
      c.fillRect(18 - ((wy * 2) % 4), wy + 1, 6, 1, [96, 198, 248, 255]);
    }
  } else if (kind === "ice") {
    c.drawLine(6, topY + 15, 16, topY + 4, PAL.frostCore, 1.4);
    c.drawLine(14, topY + 17, 25, topY + 6, PAL.frostLt, 1.2);
    c.set(10, topY + 6, PAL.white);
    c.set(22, topY + 14, PAL.white);
  } else if (kind === "fire") {
    for (const [fx, fy, r] of [[10, 15, 4.0], [17, 13, 5.2], [23, 16, 3.8]]) {
      c.fillCircle(fx, fy, r, PAL.flameMid);
      c.fillCircle(fx, fy - 1, r * 0.65, PAL.flameLt);
      c.fillCircle(fx, fy - 2, r * 0.35, PAL.flameCore);
    }
  } else if (kind === "stone") {
    // Tall fortified ashlar masonry pillar
    c.fillRect(3, 2, 26, 20, PAL.stoneDk);
    c.fillRect(4, 3, 24, 17, PAL.stoneMid);
    c.fillRect(4, 3, 24, 2, PAL.stoneLt);
    c.fillRect(4, 10, 24, 1, PAL.stoneDk);
    c.fillRect(15, 3, 1, 7, PAL.stoneDk);
    c.fillRect(10, 11, 1, 9, PAL.stoneDk);
    c.fillRect(21, 11, 1, 9, PAL.stoneDk);
    c.fillRect(13, 6, 6, 3, PAL.goldMid);
  } else if (kind === "vine") {
    c.drawLine(5, topY + 4, 26, topY + 16, PAL.vineDk, 2.2);
    c.drawLine(25, topY + 5, 6, topY + 16, PAL.vineMid, 1.8);
    for (const [vx, vy] of [[9, 10], [16, 14], [22, 11], [13, 18]]) {
      c.fillCircle(vx, vy, 1.5, PAL.vineLt);
    }
  } else if (kind === "steam") {
    for (const [sx, sy, r] of [[11, 14, 5], [17, 11, 6], [22, 15, 4.5]]) {
      c.fillCircle(sx, sy, r, [196, 214, 228, 225], true);
      c.fillCircle(sx - 1, sy - 1, r * 0.6, [238, 246, 252, 235], true);
    }
  } else if (kind === "chasm") {
    c.fillRect(3, 5, 26, 24, [10, 8, 18, 255]);
    c.drawRing(16, 17, 9, 7, [58, 30, 106, 220]);
    c.drawRing(16, 17, 5, 3.5, [118, 62, 198, 210]);
    c.set(16, 17, PAL.riftLt);
    c.set(9, 11, PAL.white);
    c.set(23, 22, PAL.frostLt);
  } else if (kind === "highground") {
    // Gilded elevated plateau cornice & elevation chevron emblem
    c.fillRect(2, topY, 28, 2, PAL.goldMid);
    c.fillRect(3, topY, 26, 1, PAL.goldLt);
    c.fillRect(2, topY + topH - 2, 28, 2, PAL.goldDk);
    c.drawLine(11, topY + 12, 16, topY + 7, PAL.goldLt, 1.4);
    c.drawLine(16, topY + 7, 21, topY + 12, PAL.goldLt, 1.4);
    c.fillRect(4, sideY + 2, 24, 1, PAL.goldDk);
  }

  c.addOutline(PAL.ink, 180);
  return c;
}

function drawHeroSprite32(heroIdx) {
  const c = createCanvas(32, 32);
  // Subtle contact shadow
  c.fillEllipse(16, 28, 8, 2.5, [10, 10, 18, 160], true);

  if (heroIdx === 0) {
    // 白棠 (Hakuto) — White hair, cyan-white frost robe, begonia hair flower, frost staff
    c.fillRect(10, 14, 12, 13, PAL.frostDk);
    c.fillRect(11, 14, 10, 12, [214, 236, 250, 255]);
    c.fillRect(14, 15, 4, 11, PAL.frostMid);
    c.fillCircle(16, 10, 5.2, [242, 246, 255, 255]); // white-silver hair
    c.fillRect(13, 9, 6, 4, PAL.skin);
    c.set(14, 11, PAL.frostDk);
    c.set(17, 11, PAL.frostDk);
    c.fillCircle(20, 7, 2.0, [255, 178, 206, 255]); // pink begonia blossom
    c.set(20, 7, PAL.white);
    // Cryo staff
    c.drawLine(24, 26, 26, 7, PAL.goldMid, 1.4);
    c.fillDiamond(26, 6, 2.5, 3.0, PAL.frostLt);
    c.set(26, 5, PAL.white);
  } else if (heroIdx === 1) {
    // 赤焰 (Sekien) — Crimson flame hair, obsidian-gold armor, blazing solar blade
    c.fillRect(10, 14, 12, 13, PAL.obsidianMid);
    c.fillRect(11, 14, 10, 6, PAL.flameDk);
    c.fillRect(9, 14, 3, 4, PAL.goldMid);
    c.fillRect(20, 14, 3, 4, PAL.goldMid);
    c.fillCircle(16, 10, 5.0, PAL.flameMid);
    c.fillDiamond(16, 5, 3.5, 3.0, PAL.flameLt);
    c.fillRect(13, 9, 6, 4, PAL.skin);
    c.set(14, 11, PAL.flameCore);
    c.set(17, 11, PAL.flameCore);
    // Solar greatsword
    c.drawLine(24, 24, 28, 6, PAL.flameMid, 2.2);
    c.drawLine(25, 22, 28, 7, PAL.flameCore, 1.0);
    c.fillRect(22, 21, 5, 2, PAL.goldLt);
  } else if (heroIdx === 2) {
    // 暗影 (Shadow) — Deep violet hood, glowing eyes, obsidian assassin cloak, twin rift daggers
    c.fillRect(9, 14, 14, 13, [28, 22, 46, 255]);
    c.fillRect(11, 15, 10, 11, PAL.riftDk);
    c.fillCircle(16, 10, 5.5, [36, 26, 58, 255]);
    c.fillRect(13, 9, 6, 4, [18, 14, 28, 255]);
    c.set(14, 11, PAL.riftLt);
    c.set(17, 11, PAL.riftLt);
    c.fillRect(11, 14, 10, 2, PAL.goldMid);
    // Twin rift daggers
    c.drawLine(6, 22, 9, 15, PAL.riftLt, 1.5);
    c.drawLine(26, 22, 23, 15, PAL.riftLt, 1.5);
  } else if (heroIdx === 3) {
    // 青蘿 (Aoiro) — Emerald hair, briar ranger mantle, thorn bow
    c.fillRect(10, 14, 12, 13, PAL.vineDk);
    c.fillRect(11, 14, 10, 9, PAL.vineMid);
    c.fillRect(12, 14, 8, 2, PAL.goldMid);
    c.fillCircle(16, 10, 5.2, PAL.vineMid);
    c.fillRect(10, 10, 3, 7, PAL.vineLt); // emerald braid
    c.fillRect(13, 9, 6, 4, PAL.skin);
    c.set(14, 11, PAL.vineLt);
    c.set(17, 11, PAL.vineLt);
    // Briar recurve bow
    c.drawRing(23, 17, 6.2, 5.0, PAL.woodLt);
    c.drawLine(23, 11, 23, 23, PAL.vineLt, 1.0);
  } else {
    // 灰燼 (Kaijin) — Silver-ash coat, floating embers, glowing obsidian lantern
    c.fillRect(10, 14, 12, 13, PAL.stoneDk);
    c.fillRect(11, 14, 10, 11, PAL.stoneMid);
    c.fillRect(13, 15, 6, 10, PAL.obsidianMid);
    c.fillRect(11, 14, 10, 2, PAL.goldLt);
    c.fillCircle(16, 10, 5.2, [198, 202, 214, 255]);
    c.fillRect(13, 9, 6, 4, PAL.skin);
    c.set(14, 11, PAL.goldLt);
    c.set(17, 11, PAL.goldLt);
    // Floating obsidian lantern
    c.fillRect(23, 11, 5, 7, PAL.goldMid);
    c.fillRect(24, 12, 3, 5, PAL.flameLt);
    c.set(25, 13, PAL.white);
  }

  c.addOutline(PAL.ink, 170);
  return c;
}

function drawEnemySprite32(enemyIdx) {
  const c = createCanvas(32, 32);
  c.fillEllipse(16, 28, 9, 2.5, [10, 10, 18, 160], true);

  if (enemyIdx === 0) {
    // AshSlime
    c.fillEllipse(16, 21, 9.5, 7.2, PAL.obsidianMid);
    c.fillEllipse(16, 20, 7.5, 5.5, PAL.flameDk);
    c.fillCircle(16, 20, 3.8, PAL.flameLt);
    c.fillCircle(12, 17, 1.5, PAL.white);
    c.set(13, 21, PAL.goldWhite);
    c.set(19, 21, PAL.goldWhite);
  } else if (enemyIdx === 1) {
    // FrostWisp
    c.fillDiamond(16, 14, 7.5, 10.0, PAL.frostDk);
    c.fillDiamond(16, 13, 5.2, 7.5, PAL.frostMid);
    c.fillDiamond(16, 12, 2.8, 4.2, PAL.frostCore);
    c.set(14, 13, PAL.ink);
    c.set(18, 13, PAL.ink);
    c.fillDiamond(7, 14, 2.0, 2.0, PAL.frostLt);
    c.fillDiamond(25, 14, 2.0, 2.0, PAL.frostLt);
  } else if (enemyIdx === 2) {
    // BriarStalker
    c.fillEllipse(16, 20, 9.5, 6.2, PAL.vineDk);
    c.fillEllipse(16, 18, 7.2, 4.5, PAL.vineMid);
    c.drawLine(8, 15, 5, 9, PAL.vineLt, 2.0);
    c.drawLine(24, 15, 27, 9, PAL.vineLt, 2.0);
    c.set(13, 18, [255, 86, 108, 255]);
    c.set(19, 18, [255, 86, 108, 255]);
    c.fillCircle(16, 12, 2.2, PAL.riftMid);
  } else if (enemyIdx === 3) {
    // RiftHound
    c.fillEllipse(16, 20, 9.2, 5.0, PAL.riftDk);
    c.fillCircle(22, 14, 4.5, PAL.riftMid);
    c.fillRect(9, 22, 3, 6, PAL.obsidianMid);
    c.fillRect(20, 22, 3, 6, PAL.obsidianMid);
    c.drawLine(7, 18, 4, 12, PAL.riftLt, 2.0);
    c.set(23, 13, PAL.goldWhite);
    c.set(15, 17, PAL.riftLt);
  } else if (enemyIdx === 4) {
    // ObsidianGolem
    c.fillRect(8, 10, 16, 16, PAL.obsidianDk);
    c.fillRect(10, 11, 12, 13, PAL.stoneDk);
    c.fillRect(5, 12, 4, 11, PAL.stoneMid);
    c.fillRect(23, 12, 4, 11, PAL.stoneMid);
    c.fillRect(11, 6, 10, 6, PAL.stoneMid);
    c.fillRect(13, 8, 2, 2, PAL.goldLt);
    c.fillRect(17, 8, 2, 2, PAL.goldLt);
    c.drawLine(12, 14, 20, 21, PAL.goldMid, 1.4);
  } else if (enemyIdx === 5) {
    // CinderWarlock (Elite)
    c.fillRect(10, 13, 12, 15, [62, 18, 28, 255]);
    c.fillRect(12, 14, 8, 13, PAL.flameDk);
    c.fillCircle(16, 10, 5.0, [48, 16, 28, 255]);
    c.drawLine(12, 7, 9, 2, PAL.goldMid, 1.8);
    c.drawLine(20, 7, 23, 2, PAL.goldMid, 1.8);
    c.set(14, 10, PAL.flameCore);
    c.set(18, 10, PAL.flameCore);
    c.fillCircle(26, 12, 3.2, PAL.flameMid);
    c.fillCircle(26, 11, 1.6, PAL.flameCore);
  } else {
    // StarColossus (BOSS!)
    c.drawRing(16, 11, 12.0, 10.4, PAL.goldLt);
    c.fillEllipse(7, 15, 4.5, 8.5, PAL.riftMid);
    c.fillEllipse(25, 15, 4.5, 8.5, PAL.riftMid);
    c.fillRect(10, 10, 12, 17, PAL.obsidianDk);
    c.fillRect(11, 11, 10, 14, PAL.obsidianMid);
    c.fillRect(10, 10, 12, 3, PAL.goldMid);
    c.fillDiamond(16, 17, 4.2, 5.2, PAL.frostLt);
    c.fillDiamond(16, 17, 2.0, 2.8, PAL.white);
    c.fillCircle(16, 7, 4.0, PAL.goldMid);
    c.set(14, 7, PAL.flameCore);
    c.set(18, 7, PAL.flameCore);
  }

  c.addOutline(PAL.ink, 170);
  return c;
}

function drawRelicCell32(relicIdx) {
  const c = createCanvas(32, 32);
  if (relicIdx === 0) {
    c.drawLine(16, 20, 16, 28, PAL.goldMid, 2.5);
    c.fillEllipse(16, 12, 8, 9, PAL.goldMid);
    c.fillEllipse(16, 12, 6, 7, PAL.frostMid);
    c.drawLine(13, 9, 18, 14, PAL.white, 1.3);
  } else if (relicIdx === 1) {
    c.fillEllipse(8, 13, 5, 3, PAL.flameMid);
    c.fillEllipse(24, 13, 5, 3, PAL.flameMid);
    c.fillCircle(16, 17, 6.5, PAL.goldMid);
    c.fillCircle(16, 17, 4.0, PAL.flameMid);
    c.fillDiamond(16, 8, 2.5, 4.5, PAL.flameCore);
  } else if (relicIdx === 2) {
    c.fillCircle(16, 16, 10, PAL.goldMid);
    c.fillCircle(16, 16, 7.5, PAL.obsidianDk);
    c.drawLine(11, 21, 21, 11, PAL.riftLt, 2.0);
    c.fillCircle(16, 16, 2.0, PAL.white);
  } else if (relicIdx === 3) {
    c.drawRing(16, 18, 9.5, 7, PAL.vineMid);
    c.drawLine(16, 11, 16, 4, PAL.vineLt, 2.2);
    c.drawLine(8, 14, 6, 7, PAL.vineMid, 2.0);
    c.drawLine(24, 14, 26, 7, PAL.vineMid, 2.0);
    c.fillDiamond(16, 5, 2, 2.5, PAL.goldLt);
  } else if (relicIdx === 4) {
    c.drawRing(16, 16, 11, 9.5, PAL.goldMid);
    c.fillDiamond(16, 16, 6.5, 9.5, PAL.frostMid);
    c.fillDiamond(15, 14, 3, 5, PAL.white);
  } else if (relicIdx === 5) {
    // HighlandCrest (golden mountain peak crest)
    c.fillRect(6, 22, 20, 4, PAL.goldMid);
    c.drawLine(7, 22, 16, 6, PAL.goldLt, 3.0);
    c.drawLine(25, 22, 16, 6, PAL.goldDk, 3.0);
    c.fillDiamond(16, 11, 3.5, 5.0, PAL.frostLt);
  } else if (relicIdx === 6) {
    // StarwoodBark (golden-bark shield)
    c.fillEllipse(16, 16, 9, 11, PAL.woodMid);
    c.drawRing(16, 16, 9.5, 7.8, PAL.goldMid);
    c.fillDiamond(16, 16, 3.5, 5.0, PAL.vineLt);
  } else if (relicIdx === 7) {
    // CinderLens (ruby magnifying focus)
    c.drawLine(21, 21, 28, 28, PAL.goldDk, 3.0);
    c.fillCircle(13, 13, 8.5, PAL.goldMid);
    c.fillCircle(13, 13, 6.2, PAL.flameMid);
    c.fillCircle(11, 11, 2.4, PAL.flameCore);
  } else if (relicIdx === 8) {
    // ObsidianIdol
    c.fillRect(10, 6, 12, 20, PAL.obsidianMid);
    c.fillRect(11, 7, 10, 4, PAL.goldMid);
    c.fillRect(12, 13, 3, 2, PAL.riftLt);
    c.fillRect(17, 13, 3, 2, PAL.riftLt);
    c.fillRect(12, 19, 8, 3, PAL.goldDk);
  } else if (relicIdx === 9) {
    // MoonlitDew (silver-cyan vial)
    c.fillRect(13, 5, 6, 4, PAL.goldMid);
    c.fillCircle(16, 19, 8.5, PAL.frostDk);
    c.fillCircle(16, 20, 6.5, PAL.frostLt);
    c.fillCircle(13, 17, 2.0, PAL.white);
  } else if (relicIdx === 10) {
    // ShatteredHourglass
    c.fillRect(8, 5, 16, 3, PAL.goldMid);
    c.fillRect(8, 24, 16, 3, PAL.goldMid);
    c.drawLine(10, 8, 22, 24, PAL.frostLt, 2.2);
    c.drawLine(22, 8, 10, 24, PAL.frostLt, 2.2);
    c.fillCircle(16, 16, 2.5, PAL.goldWhite);
  } else {
    // WorldTreeSeed
    c.fillEllipse(16, 16, 7.5, 10.5, PAL.goldMid);
    c.fillEllipse(16, 16, 5.2, 7.8, PAL.vineMid);
    c.fillDiamond(16, 14, 2.8, 4.2, PAL.goldWhite);
    c.drawLine(16, 5, 20, 2, PAL.vineLt, 1.5);
  }
  c.addOutline(PAL.ink, 170);
  return c;
}

function drawBiomeEmblem32(biomeIdx) {
  const c = createCanvas(32, 32);
  c.fillCircle(16, 16, 13, PAL.obsidianDk);
  c.drawRing(16, 16, 13.5, 11.8, PAL.goldMid);

  if (biomeIdx === 0) {
    // Forest
    drawTreeSilhouette(c, 16, 17, 0.85, PAL.woodMid, PAL.vineDk, PAL.vineMid, PAL.vineLt);
  } else if (biomeIdx === 1) {
    // Snow
    c.drawLine(16, 6, 16, 26, PAL.frostLt, 2.0);
    c.drawLine(6, 16, 26, 16, PAL.frostLt, 2.0);
    c.drawLine(9, 9, 23, 23, PAL.frostMid, 1.6);
    c.drawLine(23, 9, 9, 23, PAL.frostMid, 1.6);
    c.fillCircle(16, 16, 3.0, PAL.white);
  } else if (biomeIdx === 2) {
    // Jungle
    c.fillCircle(16, 16, 8.5, PAL.vineDk);
    c.fillCircle(12, 14, 4.5, PAL.vineMid);
    c.fillCircle(20, 14, 4.5, PAL.vineMid);
    c.fillDiamond(16, 18, 4.0, 4.0, [255, 126, 198, 255]);
    c.set(16, 18, PAL.goldWhite);
  } else if (biomeIdx === 3) {
    // Desert
    c.fillCircle(21, 10, 3.8, PAL.goldLt);
    c.drawLine(7, 23, 15, 11, PAL.goldDk, 3.0);
    c.drawLine(15, 11, 24, 23, PAL.goldMid, 3.0);
    c.fillRect(8, 21, 16, 3, PAL.goldLt);
  } else if (biomeIdx === 4) {
    // Corruption
    c.fillCircle(16, 16, 7.5, PAL.riftDk);
    c.fillCircle(15, 15, 5.2, PAL.riftMid);
    c.drawRing(16, 16, 9.5, 8.2, PAL.riftLt);
    c.set(14, 14, PAL.white);
  } else {
    // Underworld
    c.fillRect(10, 14, 12, 11, PAL.obsidianMid);
    c.fillRect(12, 17, 3, 4, PAL.flameLt);
    c.fillRect(17, 17, 3, 4, PAL.flameLt);
    c.fillCircle(16, 10, 4.8, PAL.flameMid);
    c.fillCircle(16, 9, 2.6, PAL.flameCore);
  }

  c.addOutline(PAL.ink, 170);
  return c;
}

function drawRuneEmblem32(runeIdx) {
  const c = createCanvas(32, 32);
  const fills = [PAL.flameMid, PAL.frostMid, PAL.stoneMid, PAL.vineMid, PAL.riftMid];
  const lts = [PAL.flameCore, PAL.frostCore, PAL.stoneLt, PAL.vineLt, PAL.riftLt];
  c.fillDiamond(16, 16, 12.5, 12.5, PAL.obsidianDk);
  c.fillDiamond(16, 16, 10.5, 10.5, fills[runeIdx]);
  c.fillDiamond(16, 15, 5.5, 5.5, lts[runeIdx]);
  c.set(15, 14, PAL.white);
  c.addOutline(PAL.ink, 170);
  return c;
}

function drawFrameCorner32(flipX, flipY) {
  const c = createCanvas(32, 32);
  for (let i = 0; i < 28; i++) {
    c.fillRect(i, 2, 1, 3, PAL.goldMid);
    c.fillRect(2, i, 3, 1, PAL.goldMid);
  }
  c.fillRect(2, 2, 10, 10, PAL.goldDk);
  c.fillRect(3, 3, 8, 8, PAL.goldMid);
  c.fillDiamond(7, 7, 3.5, 3.5, PAL.frostLt);
  c.set(6, 6, PAL.white);
  if (!flipX && !flipY) return c;
  const out = createCanvas(32, 32);
  for (let y = 0; y < 32; y++) {
    for (let x = 0; x < 32; x++) {
      const sx = flipX ? 31 - x : x;
      const sy = flipY ? 31 - y : y;
      out.set(x, y, c.get(sx, sy));
    }
  }
  return out;
}

function drawStatusBadge32(idx) {
  const c = createCanvas(32, 32);
  c.fillCircle(16, 16, 11.5, PAL.obsidianDk);
  c.drawRing(16, 16, 11.5, 10.0, PAL.goldDk);
  if (idx === 0) {
    // Burn
    c.fillCircle(16, 18, 5.5, PAL.flameMid);
    c.fillDiamond(16, 12, 4.0, 6.0, PAL.flameLt);
    c.fillCircle(16, 17, 2.2, PAL.flameCore);
  } else if (idx === 1) {
    // Frost
    c.drawLine(16, 8, 16, 24, PAL.frostLt, 2.0);
    c.drawLine(8, 16, 24, 16, PAL.frostLt, 2.0);
    c.fillCircle(16, 16, 3.0, PAL.white);
  } else if (idx === 2) {
    // Freeze
    c.fillRect(9, 9, 14, 14, PAL.frostMid);
    c.fillRect(11, 11, 10, 10, PAL.frostCore);
    c.drawLine(10, 22, 22, 10, PAL.frostDk, 1.5);
  } else if (idx === 3) {
    // Poison
    c.fillCircle(13, 18, 4.5, PAL.vineLt);
    c.fillCircle(20, 14, 3.5, PAL.vineMid);
    c.set(12, 16, PAL.white);
  } else if (idx === 4) {
    // Root
    c.drawLine(9, 22, 23, 10, PAL.woodLt, 2.6);
    c.drawLine(9, 10, 23, 22, PAL.vineMid, 2.4);
  } else if (idx === 5) {
    // Vulnerable
    c.drawRing(16, 16, 7.5, 5.5, [238, 66, 88, 255]);
    c.drawLine(16, 7, 16, 25, [255, 136, 148, 255], 1.5);
    c.drawLine(7, 16, 25, 16, [255, 136, 148, 255], 1.5);
  } else if (idx === 6) {
    // Phoenix Rebirth
    c.fillEllipse(11, 16, 5.5, 3.5, PAL.flameLt);
    c.fillEllipse(21, 16, 5.5, 3.5, PAL.flameLt);
    c.fillDiamond(16, 14, 3.5, 6.5, PAL.goldWhite);
  } else {
    // Shield
    c.fillEllipse(16, 16, 7.0, 8.5, PAL.frostMid);
    c.fillEllipse(16, 15, 4.5, 5.8, PAL.frostLt);
  }
  c.addOutline(PAL.ink, 170);
  return c;
}

function drawHeroPortrait48(heroIdx) {
  const c = createCanvas(48, 48);
  const bgCols = [
    [24, 46, 74, 255],
    [68, 24, 24, 255],
    [34, 20, 58, 255],
    [22, 54, 36, 255],
    [42, 44, 58, 255],
  ];
  const accentCols = [PAL.frostLt, PAL.flameLt, PAL.riftLt, PAL.vineLt, PAL.goldLt];
  c.fillRect(2, 2, 44, 44, bgCols[heroIdx]);
  c.fillCircle(24, 24, 18, [255, 255, 255, 24], true);
  // Upscale hero bust cleanly with portrait-grade details
  const spr = drawHeroSprite32(heroIdx);
  for (let y = 0; y < 26; y++) {
    for (let x = 0; x < 32; x++) {
      const col = spr.get(x, y);
      if (col[3] === 0) continue;
      const dx = Math.floor((x - 16) * 1.45 + 24);
      const dy = Math.floor(y * 1.55 + 6);
      c.fillRect(dx, dy, 2, 2, col);
    }
  }
  // Ornate portrait frame
  for (let i = 1; i < 47; i++) {
    c.set(i, 1, PAL.goldMid);
    c.set(i, 46, PAL.goldDk);
    c.set(1, i, PAL.goldMid);
    c.set(46, i, PAL.goldDk);
  }
  c.fillDiamond(5, 5, 2.5, 2.5, accentCols[heroIdx]);
  c.fillDiamond(42, 5, 2.5, 2.5, accentCols[heroIdx]);
  return c;
}

function drawAstralSheet() {
  const sheet = createCanvas(512, 256);
  const put32 = (cell, col, row) => sheet.blit(cell, col * 32, row * 32, 0, 0, 32, 32, false);

  // Row 0: 10 2.5D elevated board tiles + 4 frame corners + mini holo tree + holo ring
  const tileSpecs = [
    [[34, 38, 60], [46, 52, 82], [72, 80, 118], [20, 22, 36], [28, 32, 50], "empty", 0],
    [[34, 96, 44], [58, 146, 62], [116, 206, 94], [62, 42, 28], [94, 64, 42], "grass", 0],
    [[24, 72, 138], [38, 118, 198], [98, 194, 246], [16, 46, 92], [24, 64, 122], "water", 0],
    [[78, 152, 206], [126, 210, 246], [214, 248, 255], [48, 108, 158], [72, 142, 194], "ice", 0],
    [[118, 34, 24], [176, 62, 28], [246, 156, 56], [56, 24, 22], [86, 36, 28], "fire", 0],
    [[62, 64, 78], [98, 102, 120], [156, 162, 184], [40, 42, 54], [58, 62, 76], "stone", 2],
    [[30, 82, 38], [52, 128, 52], [112, 198, 86], [42, 56, 30], [64, 86, 44], "vine", 0],
    [[112, 128, 146], [156, 174, 194], [220, 232, 244], [68, 78, 94], [96, 110, 128], "steam", 0],
    [[12, 10, 22], [18, 14, 34], [42, 28, 72], [8, 6, 14], [14, 10, 24], "chasm", 0],
    [[54, 58, 92], [82, 88, 134], [134, 142, 196], [34, 36, 58], [58, 60, 92], "highground", 4],
  ];
  for (let i = 0; i < tileSpecs.length; i++) {
    const [a, b, c, d, e, k, lift] = tileSpecs[i];
    put32(drawElevatedTile([...a, 255], [...b, 255], [...c, 255], [...d, 255], [...e, 255], k, lift), i, 0);
  }
  put32(drawFrameCorner32(false, false), 10, 0);
  put32(drawFrameCorner32(true, false), 11, 0);
  put32(drawFrameCorner32(false, true), 12, 0);
  put32(drawFrameCorner32(true, true), 13, 0);

  // (14,0) 32x32 Holographic Shattered Realms Tree
  const holoTree32 = createCanvas(32, 32);
  drawTreeSilhouette(holoTree32, 15.5, 18, 1.1, [118, 226, 248, 220], [56, 168, 212, 180], [138, 236, 255, 225], PAL.goldWhite);
  put32(holoTree32, 14, 0);

  // (15,0) 32x32 Holographic Aura Ring
  const holoRing32 = createCanvas(32, 32);
  holoRing32.drawRing(15.5, 15.5, 14, 11.5, [118, 232, 255, 195]);
  holoRing32.drawRing(15.5, 15.5, 10, 8.8, [250, 224, 132, 210]);
  put32(holoRing32, 15, 0);

  // Row 1: 5 Heroes (0..4) + 6 Enemies (5..10) + Star Colossus Boss (11) + 4 Node Medallions (12..15)
  for (let i = 0; i < 5; i++) put32(drawHeroSprite32(i), i, 1);
  for (let i = 0; i < 7; i++) put32(drawEnemySprite32(i), 5 + i, 1);

  const drawNodeIcon = (bg, accent, shape) => {
    const c = createCanvas(32, 32);
    c.fillCircle(16, 16, 12.5, bg);
    c.drawRing(16, 16, 13, 11.2, PAL.goldMid);
    if (shape === "sword") {
      c.drawLine(9, 23, 23, 9, accent, 2.4);
      c.drawLine(9, 9, 23, 23, accent, 2.4);
    } else if (shape === "elite") {
      c.fillCircle(16, 16, 6.2, accent);
      c.drawLine(10, 11, 7, 6, PAL.goldLt, 2.0);
      c.drawLine(22, 11, 25, 6, PAL.goldLt, 2.0);
      c.set(14, 15, PAL.ink);
      c.set(18, 15, PAL.ink);
    } else if (shape === "boss") {
      c.fillDiamond(16, 16, 8.5, 8.5, accent);
      c.fillDiamond(16, 16, 4.0, 4.0, PAL.white);
    } else if (shape === "event") {
      c.fillDiamond(16, 13, 4.5, 5.5, accent);
      c.fillCircle(16, 22, 2.0, PAL.white);
    } else if (shape === "shop") {
      c.fillCircle(16, 18, 7.0, accent);
      c.fillRect(13, 9, 6, 4, PAL.goldWhite);
    } else if (shape === "relic") {
      c.fillRect(9, 12, 14, 10, accent);
      c.fillRect(9, 15, 14, 2, PAL.goldWhite);
      c.fillRect(14, 14, 4, 4, PAL.frostLt);
    } else if (shape === "rest") {
      c.fillCircle(16, 18, 5.5, PAL.flameMid);
      c.fillDiamond(16, 12, 4.0, 6.5, PAL.flameCore);
      c.drawLine(9, 23, 23, 23, PAL.woodLt, 2.5);
    } else {
      c.fillCircle(16, 16, 8.0, PAL.goldMid);
      c.fillDiamond(16, 16, 3.5, 3.5, PAL.goldWhite);
    }
    c.addOutline(PAL.ink, 170);
    return c;
  };
  put32(drawNodeIcon([48, 32, 42, 255], PAL.flameLt, "sword"), 12, 1);
  put32(drawNodeIcon([68, 22, 34, 255], PAL.flameCore, "elite"), 13, 1);
  put32(drawNodeIcon([46, 24, 72, 255], PAL.goldLt, "boss"), 14, 1);
  put32(drawNodeIcon([28, 44, 76, 255], PAL.frostLt, "event"), 15, 1);

  // Row 2: 12 Relics (0..11) + Shop/Relic/Rest/Coin icons (12..15)
  for (let i = 0; i < 12; i++) put32(drawRelicCell32(i), i, 2);
  put32(drawNodeIcon([58, 46, 22, 255], PAL.goldMid, "shop"), 12, 2);
  put32(drawNodeIcon([42, 34, 68, 255], PAL.goldMid, "relic"), 13, 2);
  put32(drawNodeIcon([24, 52, 42, 255], PAL.flameLt, "rest"), 14, 2);
  put32(drawNodeIcon([38, 34, 22, 255], PAL.goldLt, "coin"), 15, 2);

  // Row 3: 5 Elemental Runes (0..4) + 6 Terraria Biome Emblems (5..10) + 5 UI Icons (11..15)
  for (let i = 0; i < 5; i++) put32(drawRuneEmblem32(i), i, 3);
  for (let i = 0; i < 6; i++) put32(drawBiomeEmblem32(i), 5 + i, 3);

  const starFilled = createCanvas(32, 32);
  starFilled.fillDiamond(16, 16, 11, 11, PAL.goldMid);
  starFilled.fillDiamond(16, 15, 6, 6, PAL.goldWhite);
  starFilled.addOutline(PAL.ink, 170);
  put32(starFilled, 11, 3);

  const starEmpty = createCanvas(32, 32);
  starEmpty.fillDiamond(16, 16, 10, 10, PAL.obsidianMid);
  starEmpty.fillDiamond(16, 16, 6, 6, PAL.obsidianDk);
  starEmpty.addOutline(PAL.goldDk, 170);
  put32(starEmpty, 12, 3);

  const energyIcon = createCanvas(32, 32);
  energyIcon.fillDiamond(16, 16, 9, 12, PAL.frostMid);
  energyIcon.fillDiamond(15, 14, 4.5, 6.5, PAL.white);
  energyIcon.addOutline(PAL.ink, 170);
  put32(energyIcon, 13, 3);

  const ultIcon = createCanvas(32, 32);
  ultIcon.fillCircle(16, 16, 11, PAL.goldMid);
  ultIcon.fillDiamond(16, 16, 12, 4, PAL.goldWhite);
  ultIcon.fillDiamond(16, 16, 4, 12, PAL.goldWhite);
  ultIcon.addOutline(PAL.ink, 170);
  put32(ultIcon, 14, 3);

  const undoIcon = createCanvas(32, 32);
  undoIcon.drawRing(16, 17, 9, 6.5, PAL.frostLt);
  undoIcon.fillRect(6, 17, 10, 10, [0, 0, 0, 0]);
  undoIcon.fillDiamond(11, 10, 4.5, 4.5, PAL.goldWhite);
  undoIcon.addOutline(PAL.ink, 170);
  put32(undoIcon, 15, 3);

  // Row 4: 8 Status Badges (0..7) + 4 Direction Arrows (8..11) + 4 Tile Overlays (12..15)
  for (let i = 0; i < 8; i++) put32(drawStatusBadge32(i), i, 4);

  const dirs = [
    [16, 7, 16, 25, 10, 13, 22, 13],  // N
    [25, 16, 7, 16, 19, 10, 19, 22],  // E
    [16, 25, 16, 7, 10, 19, 22, 19],  // S
    [7, 16, 25, 16, 13, 10, 13, 22],  // W
  ];
  for (let i = 0; i < 4; i++) {
    const a = createCanvas(32, 32);
    const [x1, y1, x2, y2, hx1, hy1, hx2, hy2] = dirs[i];
    a.drawLine(x1, y1, x2, y2, PAL.goldLt, 3.0);
    a.drawLine(x1, y1, hx1, hy1, PAL.goldWhite, 2.6);
    a.drawLine(x1, y1, hx2, hy2, PAL.goldWhite, 2.6);
    a.addOutline(PAL.ink, 170);
    put32(a, 8 + i, 4);
  }

  const moveOverlay = createCanvas(32, 32);
  moveOverlay.fillRect(3, 5, 26, 20, [74, 196, 255, 85]);
  moveOverlay.fillDiamond(16, 15, 6, 4.5, [186, 244, 255, 175]);
  put32(moveOverlay, 12, 4);

  const targetOverlay = createCanvas(32, 32);
  targetOverlay.fillRect(3, 5, 26, 20, [244, 78, 68, 95]);
  targetOverlay.drawRing(16, 15, 8, 6.2, [255, 228, 124, 230]);
  put32(targetOverlay, 13, 4);

  const highOverlay = createCanvas(32, 32);
  highOverlay.drawLine(9, 18, 16, 10, PAL.goldLt, 2.6);
  highOverlay.drawLine(16, 10, 23, 18, PAL.goldLt, 2.6);
  highOverlay.drawLine(11, 23, 16, 17, PAL.goldWhite, 2.0);
  highOverlay.drawLine(16, 17, 21, 23, PAL.goldWhite, 2.0);
  put32(highOverlay, 14, 4);

  const selectHalo = createCanvas(32, 32);
  selectHalo.drawRing(16, 16, 14.2, 11.8, PAL.goldLt);
  selectHalo.drawRing(16, 16, 13.4, 12.6, PAL.white);
  put32(selectHalo, 15, 4);

  // Rows 5..7 (y = 160..255): 5 Hero 48x48 Bust Portraits + 64x64 Boss Bust + 64x64 Holographic Shattered Realms Tree + 64x64 Astrolabe Crest
  for (let i = 0; i < 5; i++) {
    const p = drawHeroPortrait48(i);
    sheet.blit(p, i * 48, 160, 0, 0, 48, 48, false);
  }

  // 64x64 Star Colossus Boss Bust at (256, 160)
  const boss64 = createCanvas(64, 64);
  boss64.fillCircle(32, 32, 28, [34, 20, 62, 220]);
  boss64.drawRing(32, 26, 23, 20, PAL.goldLt);
  boss64.fillEllipse(14, 34, 9, 16, PAL.riftMid);
  boss64.fillEllipse(50, 34, 9, 16, PAL.riftMid);
  boss64.fillRect(20, 20, 24, 34, PAL.obsidianDk);
  boss64.fillRect(22, 22, 20, 30, PAL.obsidianMid);
  boss64.fillRect(20, 20, 24, 5, PAL.goldMid);
  boss64.fillDiamond(32, 36, 9, 11, PAL.frostLt);
  boss64.fillDiamond(32, 36, 4.5, 6, PAL.white);
  boss64.fillCircle(32, 15, 7, PAL.goldMid);
  boss64.fillCircle(29, 15, 1.8, PAL.flameCore);
  boss64.fillCircle(35, 15, 1.8, PAL.flameCore);
  boss64.addOutline(PAL.ink, 170);
  sheet.blit(boss64, 256, 160, 0, 0, 64, 64, false);

  // 64x64 Glowing Holographic Shattered Realms Tree at (320, 160) (used by AstralSandboxTableTile.PostDraw!)
  const holoTree64 = createCanvas(64, 64);
  holoTree64.drawRing(32, 50, 20, 17, [104, 226, 255, 145], true);
  holoTree64.drawRing(32, 50, 14, 12.5, [250, 224, 132, 170], true);
  drawTreeSilhouette(holoTree64, 32, 34, 2.35, [214, 176, 86, 235], [48, 166, 214, 195], [124, 234, 255, 225], PAL.goldWhite);
  for (const [sx, sy] of [[14, 18], [50, 16], [12, 38], [52, 36], [32, 6]]) {
    holoTree64.fillDiamond(sx, sy, 2.2, 2.2, PAL.goldWhite);
  }
  sheet.blit(holoTree64, 320, 160, 0, 0, 64, 64, false);

  // 64x64 Celestial Astrolabe Crest at (384, 160)
  const crest = createCanvas(64, 64);
  crest.fillCircle(32, 32, 28, [16, 20, 38, 240]);
  crest.drawRing(32, 32, 28, 25, PAL.goldMid);
  crest.drawRing(32, 32, 19, 17, PAL.frostMid);
  crest.drawLine(32, 6, 32, 58, [214, 172, 74, 160], 1.5, true);
  crest.drawLine(6, 32, 58, 32, [214, 172, 74, 160], 1.5, true);
  crest.fillDiamond(32, 32, 9, 9, PAL.goldLt);
  crest.fillCircle(32, 32, 3.5, PAL.white);
  sheet.blit(crest, 384, 160, 0, 0, 64, 64, false);

  return encodePng(512, 256, sheet.buf);
}

export const EXPECTED_ASSET_DIMENSIONS = new Map([
  ["mod/icon.png", [80, 80]],
  ["mod/icon_small.png", [30, 30]],
  ["mod/Content/Items/FlameRuneStaff.png", [32, 32]],
  ["mod/Content/Items/FrostRuneStaff.png", [32, 32]],
  ["mod/Content/Items/WallRuneStaff.png", [32, 32]],
  ["mod/Content/Items/VineRuneStaff.png", [32, 32]],
  ["mod/Content/Items/RiftRuneStaff.png", [32, 32]],
  ["mod/Content/Items/ShatteredAstrolabeItem.png", [32, 32]],
  ["mod/Content/Tiles/AstralSandboxTableTile.png", [54, 36]],
  ["mod/Content/Items/Placeable/AstralSandboxTableItem.png", [32, 24]],
  ["mod/Content/Items/Accessories/FrostMirrorAccessory.png", [32, 32]],
  ["mod/Content/Items/Accessories/PhoenixAshAccessory.png", [32, 32]],
  ["mod/Content/Items/Accessories/RiftCompassAccessory.png", [32, 32]],
  ["mod/Content/Items/Accessories/BriarCrownAccessory.png", [32, 32]],
  ["mod/Content/Items/Accessories/AstralPrismAccessory.png", [32, 32]],
  ["mod/Assets/AstralSheet.png", [512, 256]],
]);

export function generateAllAssets() {
  return new Map([
    ["mod/icon.png", drawAstrolabeIcon(80)],
    ["mod/icon_small.png", drawAstrolabeIcon(30)],
    ["mod/Content/Items/FlameRuneStaff.png", drawRuneStaff([PAL.flameDk, PAL.flameMid, PAL.flameCore], [PAL.woodDk, PAL.woodMid, PAL.woodLt], "flame")],
    ["mod/Content/Items/FrostRuneStaff.png", drawRuneStaff([PAL.frostDk, PAL.frostMid, PAL.frostCore], [[46, 68, 98, 255], [76, 114, 158, 255], [142, 188, 226, 255]], "frost")],
    ["mod/Content/Items/WallRuneStaff.png", drawRuneStaff([PAL.stoneDk, PAL.stoneMid, PAL.stoneLt], [PAL.obsidianDk, PAL.stoneDk, PAL.stoneMid], "wall")],
    ["mod/Content/Items/VineRuneStaff.png", drawRuneStaff([PAL.vineDk, PAL.vineMid, PAL.vineLt], [PAL.woodDk, [84, 108, 56, 255], [128, 162, 76, 255]], "vine")],
    ["mod/Content/Items/RiftRuneStaff.png", drawRuneStaff([PAL.riftDk, PAL.riftMid, PAL.riftLt], [PAL.obsidianDk, PAL.riftDk, PAL.riftMid], "rift")],
    ["mod/Content/Items/ShatteredAstrolabeItem.png", drawAstrolabeItem()],
    ["mod/Content/Tiles/AstralSandboxTableTile.png", drawAstralSandboxTableTileSheet()],
    ["mod/Content/Items/Placeable/AstralSandboxTableItem.png", drawAstralSandboxTableItem()],
    ["mod/Content/Items/Accessories/FrostMirrorAccessory.png", drawAccessorySprite("frost_mirror")],
    ["mod/Content/Items/Accessories/PhoenixAshAccessory.png", drawAccessorySprite("phoenix_ash")],
    ["mod/Content/Items/Accessories/RiftCompassAccessory.png", drawAccessorySprite("rift_compass")],
    ["mod/Content/Items/Accessories/BriarCrownAccessory.png", drawAccessorySprite("briar_crown")],
    ["mod/Content/Items/Accessories/AstralPrismAccessory.png", drawAccessorySprite("astral_prism")],
    ["mod/Assets/AstralSheet.png", drawAstralSheet()],
  ]);
}

const isMain = path.resolve(process.argv[1] ?? "") === fileURLToPath(import.meta.url);
if (isMain) {
  const assets = generateAllAssets();
  let failed = false;

  for (const [relPath, expected] of assets.entries()) {
    const absPath = path.join(rootDir, relPath);
    if (checkMode) {
      if (!fs.existsSync(absPath)) {
        console.error(`[FAIL] Missing asset: ${relPath}`);
        failed = true;
        continue;
      }
      const actual = fs.readFileSync(absPath);
      if (!actual.equals(expected)) {
        console.error(`[FAIL] Asset mismatch (run npm run assets): ${relPath}`);
        failed = true;
      }
    } else {
      fs.mkdirSync(path.dirname(absPath), { recursive: true });
      fs.writeFileSync(absPath, expected);
      console.log(`[WRITE] ${relPath} (${expected.length} bytes)`);
    }
  }

  if (failed) {
    process.exit(1);
  }
  if (checkMode) {
    console.log(`[OK] Verified ${assets.size} deterministic PNG assets.`);
  }
}
