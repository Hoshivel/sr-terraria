#!/usr/bin/env node
// Deterministic zero-dependency pixel-art PNG generator for sr-terraria assets.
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

function crc32(buf) {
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

function encodePng(width, height, rgba) {
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // RGBA
  ihdr[10] = 0; // compression
  ihdr[11] = 0; // filter
  ihdr[12] = 0; // interlace

  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y++) {
    raw[y * (stride + 1)] = 0; // filter type None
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

function createCanvas(w, h) {
  const buf = Buffer.alloc(w * h * 4);
  const set = (x, y, r, g, b, a = 255) => {
    const ix = Math.round(x);
    const iy = Math.round(y);
    if (ix < 0 || ix >= w || iy < 0 || iy >= h) return;
    const o = (iy * w + ix) * 4;
    buf[o] = r;
    buf[o + 1] = g;
    buf[o + 2] = b;
    buf[o + 3] = a;
  };
  const blend = (x, y, r, g, b, a) => {
    const ix = Math.round(x);
    const iy = Math.round(y);
    if (ix < 0 || ix >= w || iy < 0 || iy >= h) return;
    const o = (iy * w + ix) * 4;
    const srcA = a / 255;
    const dstA = buf[o + 3] / 255;
    const outA = srcA + dstA * (1 - srcA);
    if (outA <= 0) return;
    buf[o] = Math.round((r * srcA + buf[o] * dstA * (1 - srcA)) / outA);
    buf[o + 1] = Math.round((g * srcA + buf[o + 1] * dstA * (1 - srcA)) / outA);
    buf[o + 2] = Math.round((b * srcA + buf[o + 2] * dstA * (1 - srcA)) / outA);
    buf[o + 3] = Math.round(outA * 255);
  };
  const fillRect = (x0, y0, rw, rh, col) => {
    for (let y = y0; y < y0 + rh; y++) {
      for (let x = x0; x < x0 + rw; x++) {
        set(x, y, col[0], col[1], col[2], col[3] ?? 255);
      }
    }
  };
  const fillCircle = (cx, cy, rad, col) => {
    const r2 = rad * rad;
    for (let y = Math.floor(cy - rad); y <= Math.ceil(cy + rad); y++) {
      for (let x = Math.floor(cx - rad); x <= Math.ceil(cx + rad); x++) {
        const dx = x - cx;
        const dy = y - cy;
        if (dx * dx + dy * dy <= r2) {
          set(x, y, col[0], col[1], col[2], col[3] ?? 255);
        }
      }
    }
  };
  const drawRing = (cx, cy, rOuter, rInner, col) => {
    for (let y = Math.floor(cy - rOuter); y <= Math.ceil(cy + rOuter); y++) {
      for (let x = Math.floor(cx - rOuter); x <= Math.ceil(cx + rOuter); x++) {
        const d = Math.hypot(x - cx, y - cy);
        if (d <= rOuter && d >= rInner) {
          set(x, y, col[0], col[1], col[2], col[3] ?? 255);
        }
      }
    }
  };
  const drawLine = (x0, y0, x1, y1, col, thickness = 1) => {
    const steps = Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0), 1) * 2;
    for (let i = 0; i <= steps; i++) {
      const t = i / steps;
      const px = x0 + (x1 - x0) * t;
      const py = y0 + (y1 - y0) * t;
      if (thickness <= 1) {
        set(px, py, col[0], col[1], col[2], col[3] ?? 255);
      } else {
        fillCircle(px, py, thickness * 0.5, col);
      }
    }
  };
  return { w, h, buf, set, blend, fillRect, fillCircle, drawRing, drawLine };
}

function drawAstrolabeIcon(size) {
  const c = createCanvas(size, size);
  const cx = (size - 1) / 2;
  const cy = (size - 1) / 2;
  const s = size / 80;

  // Rounded dark indigo backdrop.
  c.fillCircle(cx, cy, 38 * s, [14, 18, 34, 255]);
  c.drawRing(cx, cy, 38 * s, 35.5 * s, [214, 178, 92, 255]);

  // Subtle concentric rings.
  c.drawRing(cx, cy, 29 * s, 26.8 * s, [96, 118, 172, 220]);
  c.drawRing(cx, cy, 21 * s, 18.8 * s, [238, 204, 116, 255]);

  // Crosshair star axes.
  c.drawLine(cx - 26 * s, cy, cx + 26 * s, cy, [214, 178, 92, 200], Math.max(1, 2 * s));
  c.drawLine(cx, cy - 26 * s, cx, cy + 26 * s, [214, 178, 92, 200], Math.max(1, 2 * s));

  // Center celestial diamond.
  const d = 10 * s;
  for (let y = Math.floor(cy - d); y <= Math.ceil(cy + d); y++) {
    for (let x = Math.floor(cx - d); x <= Math.ceil(cx + d); x++) {
      if (Math.abs(x - cx) + Math.abs(y - cy) <= d) {
        c.set(x, y, 255, 240, 178, 255);
      }
    }
  }
  c.fillCircle(cx, cy, Math.max(1, 3.2 * s), [255, 255, 255, 255]);

  // 5 elemental gems around the outer ring.
  const gemColors = [
    [244, 92, 54, 255],   // Flame
    [98, 204, 255, 255],  // Frost
    [186, 188, 202, 255], // Wall
    [102, 212, 92, 255],  // Vine
    [184, 118, 255, 255], // Rift
  ];
  const rGem = 29 * s;
  for (let i = 0; i < 5; i++) {
    const ang = -Math.PI / 2 + (i * Math.PI * 2) / 5;
    const gx = cx + Math.cos(ang) * rGem;
    const gy = cy + Math.sin(ang) * rGem;
    c.fillCircle(gx, gy, Math.max(1.5, 5.2 * s), [14, 18, 34, 255]);
    c.fillCircle(gx, gy, Math.max(1.2, 4.0 * s), gemColors[i]);
    c.set(gx - 0.8 * s, gy - 0.8 * s, 255, 255, 255, 230);
  }

  return encodePng(size, size, c.buf);
}

function drawRuneStaff(coreColor, glowColor, shaftColor, trimColor, accentKind) {
  const c = createCanvas(32, 32);

  // Diagonal staff shaft from bottom-left (4,27) to top-right (21,10).
  c.drawLine(4, 27, 21, 10, [24, 18, 22, 255], 4.2);
  c.drawLine(5, 26, 20, 11, shaftColor, 2.2);
  c.drawLine(5, 25, 19, 11, trimColor, 0.9);

  // Bottom pommel.
  c.fillCircle(4.5, 26.5, 2.5, [24, 18, 22, 255]);
  c.fillCircle(4.5, 26.5, 1.5, trimColor);

  // Ornate head socket around (22, 9).
  c.fillCircle(22, 9, 6.2, [24, 18, 22, 255]);
  c.drawRing(22, 9, 5.8, 4.2, trimColor);

  // Elemental gem core.
  c.fillCircle(22, 9, 4.2, coreColor);
  c.fillCircle(21, 8, 2.1, glowColor);
  c.set(20, 7, 255, 255, 255, 255);

  // Subtle silhouette accents per element.
  if (accentKind === "flame") {
    c.fillCircle(25, 4, 2.0, coreColor);
    c.set(26, 2, glowColor[0], glowColor[1], glowColor[2], 255);
  } else if (accentKind === "frost") {
    c.drawLine(22, 1, 22, 16, glowColor, 1);
    c.drawLine(15, 9, 29, 9, glowColor, 1);
  } else if (accentKind === "wall") {
    c.fillRect(19, 4, 7, 3, [205, 208, 220, 255]);
    c.fillRect(17, 11, 10, 3, [152, 156, 170, 255]);
  } else if (accentKind === "vine") {
    c.drawLine(13, 18, 17, 22, [82, 190, 74, 255], 1.2);
    c.drawLine(17, 14, 13, 10, [82, 190, 74, 255], 1.2);
    c.fillCircle(26, 5, 1.5, [132, 236, 108, 255]);
  } else if (accentKind === "rift") {
    c.drawRing(22, 9, 8.2, 7.1, [206, 144, 255, 220]);
    c.set(29, 4, 240, 210, 255, 255);
  }

  return encodePng(32, 32, c.buf);
}

function drawAstrolabeItem() {
  const c = createCanvas(32, 32);
  const cx = 15.5;
  const cy = 15.5;
  c.fillCircle(cx, cy, 13.5, [20, 24, 44, 255]);
  c.drawRing(cx, cy, 13.5, 11.4, [224, 186, 94, 255]);
  c.drawRing(cx, cy, 8.2, 6.8, [120, 150, 220, 255]);
  c.drawLine(cx - 10, cy, cx + 10, cy, [224, 186, 94, 255], 1);
  c.drawLine(cx, cy - 10, cx, cy + 10, [224, 186, 94, 255], 1);
  c.fillCircle(cx, cy, 3.0, [255, 242, 184, 255]);
  c.set(15, 14, 255, 255, 255, 255);
  // Corner elemental dots.
  c.fillCircle(15.5, 4.5, 1.6, [244, 92, 54, 255]);
  c.fillCircle(26.5, 15.5, 1.6, [98, 204, 255, 255]);
  c.fillCircle(15.5, 26.5, 1.6, [102, 212, 92, 255]);
  c.fillCircle(4.5, 15.5, 1.6, [184, 118, 255, 255]);
  return encodePng(32, 32, c.buf);
}

export function generateAllAssets() {
  return new Map([
    ["mod/icon.png", drawAstrolabeIcon(80)],
    ["mod/icon_small.png", drawAstrolabeIcon(30)],
    ["mod/Content/Items/FlameRuneStaff.png", drawRuneStaff([238, 86, 42, 255], [255, 214, 96, 255], [134, 72, 46, 255], [224, 178, 84, 255], "flame")],
    ["mod/Content/Items/FrostRuneStaff.png", drawRuneStaff([66, 184, 244, 255], [208, 248, 255, 255], [76, 108, 148, 255], [200, 224, 246, 255], "frost")],
    ["mod/Content/Items/WallRuneStaff.png", drawRuneStaff([148, 152, 166, 255], [224, 228, 236, 255], [96, 86, 78, 255], [206, 176, 102, 255], "wall")],
    ["mod/Content/Items/VineRuneStaff.png", drawRuneStaff([72, 186, 68, 255], [174, 248, 134, 255], [88, 112, 62, 255], [198, 176, 98, 255], "vine")],
    ["mod/Content/Items/RiftRuneStaff.png", drawRuneStaff([156, 86, 238, 255], [234, 196, 255, 255], [68, 56, 98, 255], [218, 184, 104, 255], "rift")],
    ["mod/Content/Items/ShatteredAstrolabeItem.png", drawAstrolabeItem()],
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
