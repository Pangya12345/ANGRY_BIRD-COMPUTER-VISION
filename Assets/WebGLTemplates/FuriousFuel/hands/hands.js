// Turns the player's hands into the slingshot, inside the web page. Same rules as tracker/tracker.py:
//   two hands  point with one, pinch and pull away with the other
//   one hand   point with the index finger, pinch, pull down, open the fingers
// The camera picture is only looked at here, in the player's own browser.
"use strict";
(() => {
  const THUMB = 4, INDEX = 8, MIDDLE = 12, INDEX_KNUCKLE = 5, MIDDLE_KNUCKLE = 9, PINKY_KNUCKLE = 17;
  const PINCH_CLOSE = 0.38, PINCH_OPEN = 0.58; // fingertip gap / palm length, with hysteresis
  const PINCH_FRAMES = 2;   // frames a change must last, which rejects single-frame glitches
  const LOST_GRACE = 0.4;   // seconds a pose is held when a hand drops out
  const STYLE_DELAY = 0.5;  // seconds another way of playing must be visible before switching to it
  const VIEW_WIDTH = 384;
  const BONES = [[0, 1], [1, 2], [2, 3], [3, 4], [0, 5], [5, 6], [6, 7], [7, 8], [5, 9], [9, 10], [10, 11], [11, 12],
    [9, 13], [13, 14], [14, 15], [15, 16], [13, 17], [17, 18], [18, 19], [19, 20], [0, 17]];

  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
  const gap = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], (a[2] || 0) - (b[2] || 0));
  const flat = (p, aspect) => [p[0] * aspect, p[1]];

  /** One Euro filter: heavy smoothing when still, little lag when moving (Casiez et al., 2012). */
  class OneEuro {
    constructor(cutoff, beta) { this.cutoff = cutoff; this.beta = beta; this.reset(); }
    reset() { this.x = null; this.dx = 0; }
    next(value, dt) {
      const alpha = (cutoff) => 1 / (1 + 1 / (2 * Math.PI * cutoff * dt));
      if (this.x === null) return (this.x = value);
      this.dx += alpha(1) * ((value - this.x) / dt - this.dx);
      this.x += alpha(this.cutoff + this.beta * Math.abs(this.dx)) * (value - this.x);
      return this.x;
    }
  }

  class Pinch {
    constructor() { this.closed = false; this.pending = 0; }
    update(ratio) {
      const change = this.closed ? ratio > PINCH_OPEN : ratio < PINCH_CLOSE;
      this.pending = change ? this.pending + 1 : 0;
      if (this.pending >= PINCH_FRAMES) { this.closed = !this.closed; this.pending = 0; }
      return this.closed;
    }
  }

  /** Palm length in picture heights; the wider of two spans, so a hand pointing at the camera does not shrink. */
  const palmSize = (hand, aspect) => {
    const p = (i) => flat(hand[i], aspect);
    return Math.max(gap(p(0), p(MIDDLE_KNUCKLE)), gap(p(INDEX_KNUCKLE), p(PINKY_KNUCKLE)) * 1.25, 0.02);
  };

  /** Thumb-to-finger gap in palm lengths. A pointing hand rests its thumb on the curled middle finger, which is no pinch. */
  const pinchGap = (world) => {
    let tips = gap(world[THUMB], world[INDEX]);
    const pointing = gap(world[0], world[INDEX]) > 1.5 * gap(world[0], world[INDEX_KNUCKLE]);
    if (!pointing) tips = Math.min(tips, gap(world[THUMB], world[MIDDLE]));
    return tips / Math.max(gap(world[0], world[MIDDLE_KNUCKLE]), 1e-4);
  };

  class Sling {
    constructor() {
      this.style = null;
      this.wanted = null;
      this.wantedSince = 0;
      this.centers = {}; // per style: the fingertip position that means "aim at the middle of the fort"
      this.reach = null;
      this.fingertip = null;
      this.lastSeen = -99;
      this.steadySince = null;
      this.aimX = new OneEuro(1.1, 2.5);
      this.aimY = new OneEuro(1.1, 2.5);
      this.pull = new OneEuro(1.4, 1.2);
      this.out = { aim_x: 0, aim_y: 0, pull_strength: 0, is_pinched: false, tracked: false, style: "" };
      this.forget();
    }

    forget() {
      this.pinch = new Pinch();
      this.grab = 0;
      this.anchor = null;
      this.lastHands = null;
      this.trail = []; // recent [time, aim x, aim y], to undo the jerk of pinching
      this.aimX.reset(); this.aimY.reset(); this.pull.reset();
    }

    update(image, world, aspect, now, dt) {
      this.chooseStyle(image.length === 0 ? null : image.length === 1 ? "solo" : "hands", now);
      const seen = this.style === "hands" ? image.length >= 2 && this.twoHands(image, world, aspect, dt)
        : this.style === "solo" ? image.length >= 1 && this.oneHand(image, world, aspect, now, dt) : false;
      if (seen) {
        this.lastSeen = now;
        this.steadySince = this.steadySince || now;
        if (!this.centers[this.style] && now - this.steadySince > 1) this.recenter();
      } else this.steadySince = null;
      const tracked = now - this.lastSeen < LOST_GRACE;
      if (!tracked) this.forget(); // the game treats this as "cancel", so losing a hand never fires the bird
      this.out.is_pinched = this.pinch.closed;
      this.out.tracked = tracked;
      this.out.style = this.style || "";
      return this.out;
    }

    chooseStyle(wanted, now) {
      if (!wanted || this.pinch.closed) { this.wanted = null; return; } // never change in the middle of a draw
      if (wanted !== this.wanted) { this.wanted = wanted; this.wantedSince = now; }
      if (wanted !== this.style && (!this.style || now - this.wantedSince > STYLE_DELAY)) {
        this.style = wanted;
        this.reach = null;
        this.steadySince = null;
        this.forget();
      }
    }

    /** The whole aiming area must lie inside the picture, whatever the player chose as the centre. */
    center() {
      const c = this.centers[this.style] || [0.5, 0.47];
      return [0, 1].map((i) => clamp(c[i], this.reach[i] + 0.03, 0.97 - this.reach[i]));
    }

    setAim(tip, palm, aspect, dt) {
      const height = clamp(palm * 1.5, 0.14, 0.28), wanted = [height / aspect * 1.25, height];
      this.fingertip = [tip[0], tip[1]];
      this.reach = this.reach ? this.reach.map((r, i) => r + 0.05 * (wanted[i] - r)) : wanted;
      const c = this.center();
      this.out.aim_x = clamp(this.aimX.next((tip[0] - c[0]) / this.reach[0], dt), -1, 1);
      this.out.aim_y = clamp(this.aimY.next(-(tip[1] - c[1]) / this.reach[1], dt), -1, 1);
    }

    setPull(value, dt) { this.out.pull_strength = clamp(this.pull.next(clamp(value, -0.2, 1.3), dt), 0, 1); }

    twoHands(image, world, aspect, dt) {
      const wrists = [0, 1].map((i) => flat(image[i][0], aspect)), ratios = [0, 1].map((i) => pinchGap(world[i]));
      let front = ratios[0] >= ratios[1] ? 0 : 1;
      if (this.lastHands) { // follow each hand from frame to frame
        const straight = gap(wrists[0], this.lastHands[0]) + gap(wrists[1], this.lastHands[1]);
        const crossed = gap(wrists[1], this.lastHands[0]) + gap(wrists[0], this.lastHands[1]);
        front = straight <= crossed ? 0 : 1;
        if (!this.pinch.closed && ratios[front] < PINCH_CLOSE && ratios[1 - front] > PINCH_OPEN) front = 1 - front;
      }
      const back = 1 - front, palm = (palmSize(image[0], aspect) + palmSize(image[1], aspect)) / 2;
      this.lastHands = [wrists[front], wrists[back]];
      this.setAim(image[front][INDEX], palm, aspect, dt);
      const apart = gap(wrists[0], wrists[1]) / palm, before = this.pinch.closed;
      if (this.pinch.update(ratios[back]) && !before) this.grab = Math.min(apart, 3);
      this.setPull(this.pinch.closed ? (apart - this.grab) / 3 : 0, dt);
      return true;
    }

    oneHand(image, world, aspect, now, dt) {
      let i = 0;
      if (this.lastHands && image.length > 1)
        i = gap(flat(image[0][0], aspect), this.lastHands[0]) <= gap(flat(image[1][0], aspect), this.lastHands[0]) ? 0 : 1;
      const hand = image[i], knuckle = [hand[MIDDLE_KNUCKLE][0], hand[MIDDLE_KNUCKLE][1]], wrist = flat(hand[0], aspect);
      this.lastHands = [wrist, wrist];
      const palm = palmSize(hand, aspect), before = this.pinch.closed;
      if (this.pinch.update(pinchGap(world[i]))) {
        if (!before || !this.anchor) {
          // Closing the fingers drags the fingertip down, so take the aim from just before.
          const steady = this.trail.filter((t) => t[0] <= now - 0.18).pop();
          this.anchor = { at: knuckle, aim: steady ? [steady[1], steady[2]] : [this.out.aim_x, this.out.aim_y], palm };
        }
        const { at, aim, palm: size } = this.anchor;
        this.fingertip = [hand[INDEX][0], hand[INDEX][1]];
        this.out.aim_x = clamp(this.aimX.next(aim[0] - (knuckle[0] - at[0]) * aspect / size * 0.25, dt), -1, 1); // like a real sling
        this.out.aim_y = clamp(this.aimY.next(aim[1], dt), -1, 1);
        this.setPull((knuckle[1] - at[1]) / size / 1.7, dt);
        return true;
      }
      this.anchor = null;
      this.setAim(hand[INDEX], palm, aspect, dt);
      this.trail.push([now, this.out.aim_x, this.out.aim_y]);
      if (this.trail.length > 30) this.trail.shift();
      this.setPull(0, dt);
      return true;
    }

    recenter() { if (this.fingertip && this.style) this.centers[this.style] = this.fingertip.slice(); }
  }

  const folder = new URL("./", document.currentScript.src).href;
  const video = document.createElement("video");
  video.muted = video.playsInline = true;
  const shot = document.createElement("canvas"), small = shot.getContext("2d", { willReadFrequently: false });
  const probe = document.createElement("canvas"), dots = probe.getContext("2d", { willReadFrequently: true });
  probe.width = 16; probe.height = 9;

  let worker = null, ready = false, running = false, busy = false, turn = 0, opening = false;
  let stream = null, camera = 0, sling = new Sling(), inbox = [], fps = 0, last = 0, lastCheck = 0, dark = 0, stamp = 1, picture = false, fresh = false, seenTime = -1;

  const tell = (status) => push({ tracked: false, status });
  const push = (packet) => { inbox.push(JSON.stringify(packet)); if (inbox.length > 120) inbox.shift(); };

  function loadWorker() {
    if (worker) return;
    worker = new Worker(folder + "worker.js");
    worker.onmessage = ({ data }) => {
      if (data.ready) { ready = true; return; }
      if (data.failed) { drop(); return; }
      busy = false;
      if (running && stream) digest(data);
    };
    worker.onerror = drop;
    worker.postMessage({ load: true });
  }

  let broken = false;
  function drop() { // the files did not load, or this browser cannot run them: the mouse still works
    broken = true;
    ready = busy = false;
    if (worker) worker.terminate();
    worker = null;
  }

  async function open() {
    const mine = ++turn;
    close();
    opening = true;
    try {
      const wish = { width: { ideal: 960 }, height: { ideal: 540 }, frameRate: { ideal: 30 } };
      const cameras = (await navigator.mediaDevices.enumerateDevices()).filter((d) => d.kind === "videoinput" && d.deviceId);
      if (cameras.length) wish.deviceId = { ideal: cameras[camera % cameras.length].deviceId };
      const got = await navigator.mediaDevices.getUserMedia({ video: wish, audio: false });
      if (mine !== turn || !running) { got.getTracks().forEach((t) => t.stop()); return; }
      stream = got;
      video.srcObject = got;
      got.getVideoTracks()[0].onended = () => { if (stream === got) close(); }; // unplugged
      await video.play();
    } catch (error) {
      if (mine === turn) console.warn("No camera:", error.name || error); // refused, missing, in use, or a page without https
    }
    if (mine === turn) opening = false;
  }

  function close() {
    if (stream) stream.getTracks().forEach((t) => t.stop());
    stream = null;
    video.srcObject = null;
    picture = false;
  }

  let retryAt = 0;
  function beat(now) {
    if (!running) return;
    requestAnimationFrame(beat);
    now /= 1000;
    if (now - lastCheck > 0.25) {
      lastCheck = now;
      if (broken) tell("no_model");
      else if (opening || stream && !ready) tell("starting");
      else if (!stream) {
        tell("no_camera");
        if (now > retryAt) { retryAt = now + 4; listen(); }
      }
    }
    if (!stream || !ready || busy || video.readyState < 2 || video.currentTime === seenTime) return;
    seenTime = video.currentTime;
    const width = VIEW_WIDTH, height = Math.max(2, Math.round(VIEW_WIDTH * video.videoHeight / video.videoWidth / 2) * 2);
    busy = true;
    // Mirrored, so that moving your hand to your right aims right.
    const large = { width: 640, height: Math.round(640 * video.videoHeight / video.videoWidth) };
    if (!frame || frame.width !== large.width || frame.height !== large.height) frame = Object.assign(document.createElement("canvas"), large);
    const ink = frame.getContext("2d");
    ink.setTransform(-1, 0, 0, 1, large.width, 0);
    ink.filter = dark > 0.02 && dark < 0.35 ? "brightness(" + clamp(0.4 / Math.max(dark, 0.08), 1, 3) + ")" : "none"; // lifts dim rooms
    ink.drawImage(video, 0, 0, large.width, large.height);
    if (shot.width !== width || shot.height !== height) { shot.width = width; shot.height = height; }
    small.drawImage(frame, 0, 0, width, height);
    createImageBitmap(frame).then((bitmap) => {
      if (!worker) { bitmap.close(); return; }
      worker.postMessage({ frame: bitmap, stamp: (stamp = Math.max(stamp + 1, Math.round(performance.now()))) }, [bitmap]);
    }, () => { busy = false; });
  }
  let frame = null;

  /** After a refusal only a fresh permission helps, so ask again only if the browser would not nag. */
  async function listen() {
    try {
      const state = navigator.permissions && (await navigator.permissions.query({ name: "camera" })).state;
      if (state === "denied" || state === "prompt" && tried) return;
    } catch (error) { if (tried) return; }
    tried = true;
    if (running && !stream && !opening) open();
  }
  let tried = false;

  function digest({ image, world }) {
    const now = performance.now() / 1000, dt = clamp(now - last, 0.001, 0.2);
    last = now;
    fps += 0.1 * (1 / dt - fps);
    dots.drawImage(video, 0, 0, 16, 9);
    const pixels = dots.getImageData(0, 0, 16, 9).data;
    let sum = 0;
    for (let i = 0; i < pixels.length; i += 4) sum += Math.max(pixels[i], pixels[i + 1], pixels[i + 2]);
    dark += 0.1 * (sum / (pixels.length / 4) / 255 - dark);
    const out = sling.update(image, world, frame.width / frame.height, now, dt);
    push(Object.assign({}, out, { status: dark < 0.025 ? "dark" : "ok", fps: Math.round(fps) }));
    draw(image, out);
    picture = fresh = true;
  }

  function draw(hands, out) {
    const w = shot.width, h = shot.height, dot = (p, r, color) => { small.fillStyle = color; small.beginPath(); small.arc(p[0] * w, p[1] * h, r, 0, 7); small.fill(); };
    small.lineWidth = 2;
    small.lineCap = "round";
    small.strokeStyle = "#5AE66E";
    small.beginPath();
    for (const hand of hands) for (const [a, b] of BONES) { small.moveTo(hand[a][0] * w, hand[a][1] * h); small.lineTo(hand[b][0] * w, hand[b][1] * h); }
    small.stroke();
    for (const hand of hands) for (const p of hand) dot(p, 2.2, "#FFFFFF");
    if (!out.tracked || !sling.fingertip || !sling.reach) return;
    const c = sling.center(), color = out.is_pinched ? "#FF9628" : "#3CDCFF";
    small.lineWidth = 1;
    small.strokeStyle = "#FFFFFF";
    small.strokeRect((c[0] - sling.reach[0]) * w, (c[1] - sling.reach[1]) * h, sling.reach[0] * 2 * w, sling.reach[1] * 2 * h);
    small.lineWidth = 2.5;
    small.strokeStyle = color;
    small.beginPath();
    small.arc(sling.fingertip[0] * w, sling.fingertip[1] * h, 8, 0, 7);
    small.stroke();
    dot(sling.fingertip, 2.5, color);
  }

  window.FuriousHands = {
    start() {
      if (running) return;
      running = true;
      tried = broken = false;
      dark = 0.5;
      inbox = [];
      sling = new Sling();
      loadWorker();
      open();
      requestAnimationFrame(beat);
    },
    stop() { running = busy = opening = false; turn++; close(); inbox = []; },
    next() { camera++; tried = false; if (running) open(); },
    center() { sling.recenter(); },
    read() { return inbox.shift() || ""; },
    /** The panel's picture; with fresh only if it changed. */
    view(onlyNew) {
      if (!picture || onlyNew && !fresh) return null;
      if (onlyNew) fresh = false;
      return shot;
    },
    test: { Sling },
  };
})();
