// Finds the hand in camera pictures, off the main thread so the game keeps its frame rate.
// hands.js starts two of these where the processor has room.
// MediaPipe (Apache 2.0, see LICENSE-mediapipe.txt) and its model are served with the game: nothing is sent anywhere.
"use strict";
var exports = {}, module = { exports: exports };

// The models run on the processor, which leaves the graphics card to the game. MediaPipe still hands every picture to the
// graphics card and reads it back, and that makes the game wait. The pixels are already here, so the answer comes from memory.
let pixels = null, width = 0, height = 0;
const getContext = OffscreenCanvas.prototype.getContext;
OffscreenCanvas.prototype.getContext = function (kind, options) {
  const gl = getContext.call(this, kind, options);
  if (!gl || !kind.startsWith("webgl") || gl.furious) return gl;
  gl.furious = true;
  const read = gl.readPixels.bind(gl);
  gl.readPixels = (x, y, w, h, format, type, target, at = 0) => {
    if (pixels && !x && !y && w === width && h === height && format === gl.RGBA && type === gl.UNSIGNED_BYTE && target instanceof Uint8Array) target.set(pixels, at);
    else read(x, y, w, h, format, type, target, at);
  };
  return gl;
};

importScripts("vision_bundle.js");
const { HandLandmarker } = module.exports.HandLandmarker ? module.exports : exports;

let finder = null, buffer = null, level = 0.5, lift = null, lifted = 1, canvas = null;

async function load() {
  const at = (name) => new URL(name, location).href;
  const files = { wasmLoaderPath: at("vision_wasm_internal.js"), wasmBinaryPath: at("vision_wasm_internal.wasm") };
  finder = await HandLandmarker.createFromOptions(files, {
    baseOptions: { modelAssetPath: at("hand_landmarker.task"), delegate: "CPU" }, runningMode: "VIDEO",
    numHands: 1, // looking for a second one in every picture would take twice as long
    minHandDetectionConfidence: 0.4, minHandPresenceConfidence: 0.4, minTrackingConfidence: 0.4,
  });
  finder.detectForVideo(new ImageData(320, 180), 1); // so that the first real picture is not the slow one
}

/** The picture as plain bytes, without asking the graphics card where the browser allows it. */
async function grab(frame) {
  const w = frame.displayWidth || frame.width, h = frame.displayHeight || frame.height;
  if (!buffer || width !== w || height !== h) { buffer = new Uint8ClampedArray(w * h * 4); width = w; height = h; }
  if (frame.copyTo && frame.visibleRect.width === w && frame.visibleRect.height === h) {
    try {
      await frame.copyTo(buffer, { format: "RGBA", layout: [{ offset: 0, stride: w * 4 }] });
      return;
    } catch (error) { /* an older browser: draw it instead */ }
  }
  if (!canvas || canvas.width !== w || canvas.height !== h) canvas = new OffscreenCanvas(w, h);
  const ink = canvas.getContext("2d", { willReadFrequently: true });
  ink.drawImage(frame, 0, 0, w, h);
  buffer.set(ink.getImageData(0, 0, w, h).data);
}

/** Measures the light and lifts dark or backlit pictures, as tracker.py does. */
function brighten() {
  let sum = 0, n = 0;
  for (let i = 0; i < buffer.length; i += 4 * 211) { sum += Math.max(buffer[i], buffer[i + 1], buffer[i + 2]); n++; }
  level += 0.3 * (sum / n / 255 - level);
  if (level > 0.37 || level < 0.02) return;
  const gamma = Math.max(0.35, Math.min(1, Math.log(0.5) / Math.log(level)));
  if (!lift || Math.abs(gamma - lifted) > 0.04) {
    lifted = gamma;
    lift = Uint8ClampedArray.from({ length: 256 }, (_, i) => Math.pow(i / 255, gamma) * 255);
  }
  for (let i = 0; i < buffer.length; i += 4) { buffer[i] = lift[buffer[i]]; buffer[i + 1] = lift[buffer[i + 1]]; buffer[i + 2] = lift[buffer[i + 2]]; }
}

/** The small mirrored picture for the game's camera panel. Made here, so the game itself spends no time on it. */
function small(w) {
  const h = Math.max(2, Math.round(w * height / width / 2) * 2), from = new Uint32Array(buffer.buffer), to = new Uint32Array(w * h), across = new Int32Array(w);
  for (let x = 0; x < w; x++) across[x] = Math.min(width - 2, Math.floor((w - 1 - x + 0.5) * width / w));
  for (let y = 0, i = 0; y < h; y++) {
    const row = Math.min(height - 2, Math.floor((y + 0.5) * height / h)) * width;
    for (let x = 0; x < w; x++, i++) { // the mean of two neighbours, for softer edges
      const at = row + across[x];
      to[i] = ((from[at] >>> 1) & 0x7f7f7f7f) + ((from[at + width + 1] >>> 1) & 0x7f7f7f7f) | 0xff000000;
    }
  }
  return { pixels: new Uint8ClampedArray(to.buffer), w, h };
}

onmessage = async ({ data }) => {
  if (data.load) {
    try { await load(); postMessage({ ready: true }); }
    catch (error) { console.warn("Camera tracking is not available:", error); postMessage({ failed: true }); }
    return;
  }
  const began = performance.now();
  let image = [], world = [], view = null;
  try {
    await grab(data.frame);
    brighten();
    view = small(data.view);
    pixels = buffer;
    const found = finder.detectForVideo(new ImageData(buffer, width, height), data.stamp);
    // Mirrored, so that moving your hand to your right aims right.
    image = found.landmarks.map((list) => list.map((p) => [1 - p.x, p.y, p.z]));
    world = found.worldLandmarks.map((list) => list.map((p) => [-p.x, p.y, p.z]));
  } catch (error) {
    console.warn("Camera tracking skipped a picture:", error);
  }
  pixels = null;
  data.frame.close();
  postMessage({ image, world, level, view, taken: data.taken, aspect: width / Math.max(1, height), cost: performance.now() - began }, view ? [view.pixels.buffer] : []);
};
