// Finds hands in camera pictures, off the main thread so the game keeps its frame rate.
// MediaPipe (Apache 2.0, see LICENSE-mediapipe.txt) and its model are served with the game: nothing is sent anywhere.
"use strict";
var exports = {}, module = { exports: exports };
importScripts("vision_bundle.js");
const { HandLandmarker } = module.exports.HandLandmarker ? module.exports : exports;

let hands = null;

async function load(delegate) {
  const files = { wasmLoaderPath: new URL("vision_wasm_internal.js", location).href, wasmBinaryPath: new URL("vision_wasm_internal.wasm", location).href };
  return HandLandmarker.createFromOptions(files, {
    baseOptions: { modelAssetPath: new URL("hand_landmarker.task", location).href, delegate },
    runningMode: "VIDEO", numHands: 2,
    minHandDetectionConfidence: 0.4, minHandPresenceConfidence: 0.4, minTrackingConfidence: 0.4,
  });
}

onmessage = async ({ data }) => {
  if (data.load) {
    for (const delegate of ["GPU", "CPU"]) {
      try {
        hands = await load(delegate);
        const blank = new OffscreenCanvas(320, 180);
        blank.getContext("2d").fillRect(0, 0, 320, 180);
        hands.detectForVideo(blank, 1); // some graphics cards only fail here
        postMessage({ ready: true, delegate });
        return;
      } catch (error) {
        console.warn("Hand tracking on the " + delegate + " is not available:", error);
        hands = null;
      }
    }
    postMessage({ failed: true });
    return;
  }
  let image = [], world = [];
  try {
    const found = hands.detectForVideo(data.frame, data.stamp);
    const flat = (list) => list.map((hand) => hand.map((p) => [p.x, p.y, p.z]));
    image = flat(found.landmarks);
    world = flat(found.worldLandmarks);
  } catch (error) {
    console.warn("Hand tracking skipped a picture:", error);
  }
  data.frame.close();
  postMessage({ image, world });
};
