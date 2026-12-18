// Turns the player's bare hands into the slingshot, inside the web page. Same rules as tracker/tracker.py:
//   aim    point with the tip of the index finger
//   grab   pinch, or close the hand
//   power  how far the elbow and the arm are pulled back since the grab, and how far the hand has moved away from the screen
//   fire   open the hand
// The line of movement is red until the player is in the right position to shoot, then green.
// With two hands one points while the other pulls. With one hand the aim stays where it was at the grab.
// The camera picture is only looked at here, in the player's own browser.
"use strict";
(() => {
  const THUMB = 4, INDEX = 8, MIDDLE = 12, INDEX_KNUCKLE = 5, MIDDLE_KNUCKLE = 9, PINKY_KNUCKLE = 17;
  const SHOULDER = [11, 12], ELBOW = [13, 14], WRIST = [15, 16];
  const GRIP_CLOSE = 0.38, GRIP_OPEN = 0.58, GRIP_WIDE = 0.85; // see grip(); wide open needs no second look
  const LOST_GRACE = 0.4, HELD_GRACE = 0.9; // seconds a hand may be missing; longer in the middle of a draw
  const STYLE_DELAY = 0.5;  // seconds another way of playing must be visible before switching to it
  const READY_PULL = 0.62;  // the gold mark on the game's power gauge: from here on the bird reaches the target
  const FULL_DRAW = 0.45;   // metres the hand moves away from the screen for full power
  const AHEAD = 0.045;      // seconds the aim runs ahead, to make up for the time a picture takes
  const TRAIL = 0.9;        // seconds the line of movement stays visible
  const VIEW_WIDTH = 448;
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
      this.dx += alpha(2) * ((value - this.x) / dt - this.dx);
      this.x += alpha(this.cutoff + this.beta * Math.abs(this.dx)) * (value - this.x);
      return this.x;
    }
  }

  /** Open or closed hand, with hysteresis. A change must last two pictures, which rejects single-picture glitches. */
  class Grip {
    constructor() { this.closed = false; this.pending = 0; }
    update(ratio) {
      const change = this.closed ? ratio > GRIP_OPEN : ratio < GRIP_CLOSE;
      this.pending = change ? this.pending + 1 : 0;
      if (this.pending >= 2 || change && this.closed && ratio > GRIP_WIDE) { this.closed = !this.closed; this.pending = 0; }
      return this.closed;
    }
  }

  /** Palm length in picture heights; the wider of two spans, so a hand pointing at the camera does not shrink. */
  const palmSize = (hand, aspect) => {
    const p = (i) => flat(hand[i], aspect);
    return Math.max(gap(p(0), p(MIDDLE_KNUCKLE)), gap(p(INDEX_KNUCKLE), p(PINKY_KNUCKLE)) * 1.25, 0.02);
  };

  /** How large the hand appears for its real size: falls as it moves away from the camera, however it is turned. */
  const closeness = (hand, world, aspect) => {
    let seen = 0, real = 0;
    for (const [a, b] of BONES) {
      seen += gap(flat(hand[a], aspect), flat(hand[b], aspect));
      real += Math.hypot(world[a][0] - world[b][0], world[a][1] - world[b][1]);
    }
    return Math.max(seen / Math.max(real, 1e-4), 1e-4);
  };

  /** Metres from the camera, for the usual webcam lens. */
  const distance = (near) => 0.9 / near;

  /** How open the hand is: the smaller of the pinch gap and the stretch of the index and middle fingers. A pointing hand
      rests its thumb on the curled middle finger, which is neither a pinch nor a fist. */
  const grip = (world) => {
    const palm = Math.max(gap(world[0], world[MIDDLE_KNUCKLE]), 1e-4);
    const stretch = (tip, knuckle) => gap(world[0], world[tip]) / Math.max(gap(world[0], world[knuckle]), 1e-4);
    const index = stretch(INDEX, INDEX_KNUCKLE), middle = stretch(MIDDLE, MIDDLE_KNUCKLE);
    const pinch = gap(world[THUMB], world[INDEX]);
    if (index > 1.5) return pinch / palm;
    return Math.min(Math.min(pinch, gap(world[THUMB], world[MIDDLE])) / palm, 0.2 + Math.max(0, (index + middle) / 2 - 1.05) * 1.15);
  };

  class Sling {
    constructor() {
      this.style = null;    // "hands" or "solo"
      this.wanted = null;
      this.wantedSince = 0;
      this.centers = {};    // per style: the fingertip position that means "aim at the middle of the fort"
      this.reach = null;    // how far the fingertip travels from the centre to the edge of the aiming area
      this.fingertip = null;
      this.lastSeen = -99;
      this.steadySince = null;
      this.full = 1;        // how much of the expected elbow travel this player uses for a full draw; learned
      this.aimX = new OneEuro(1.5, 3.5);
      this.aimY = new OneEuro(1.5, 3.5);
      this.pull = new OneEuro(2, 2.5);
      this.out = { aim_x: 0, aim_y: 0, pull_strength: 0, is_pinched: false, tracked: false, style: "", ready: false, hint: "" };
      this.forget();
    }

    forget() {
      this.grip = new Grip();
      this.anchor = null;    // what the grab looked like: power and the one-handed aim are measured from there
      this.lastHands = null; // [pointing wrist, pulling wrist] in the previous picture
      this.recent = [];      // recent [time, aim x, aim y], to undo the jerk of grabbing
      this.arm = null;       // [shoulder, elbow, wrist] of the pulling arm in the picture
      this.puller = null;    // where the pulling hand is in the picture
      this.palm = 0.1;
      this.near = 1;         // how large the pulling hand appears, see closeness()
      this.aimX.reset(); this.aimY.reset(); this.pull.reset();
    }

    /** hands: { image, world }; body: { image, world, seen } or null. All of it mirrored, x and y from 0 to 1. */
    update(hands, body, aspect, now, dt) {
      const count = hands.image.length;
      this.chooseStyle(count === 0 ? null : count === 1 ? "solo" : "hands", now);
      this.arm = null;
      const was = this.grip.closed;
      const seen = this.style === "hands" ? this.twoHands(hands, body, aspect, now, dt) : this.style === "solo" ? this.oneHand(hands, body, aspect, now, dt) : false;
      if (was && !this.grip.closed) this.learn();
      if (!this.grip.closed) this.anchor = null;
      if (seen) {
        this.lastSeen = now;
        if (this.steadySince === null) this.steadySince = now;
        if (!this.centers[this.style] && now - this.steadySince > 1) this.recenter();
      } else this.steadySince = null;
      const tracked = now - this.lastSeen < (this.grip.closed ? HELD_GRACE : LOST_GRACE);
      if (!tracked) this.forget(); // the game treats this as "cancel", so losing a hand never fires the bird
      this.out.is_pinched = this.grip.closed;
      this.out.tracked = tracked;
      this.out.style = this.style || "";
      this.judge(hands);
      return this.out;
    }

    /** Is this the right position to shoot? Says so, or names the next step. */
    judge({ image, world }) {
      const o = this.out, pulled = o.pull_strength;
      o.ready = o.is_pinched && pulled >= (o.ready ? READY_PULL - 0.03 : READY_PULL); // no flicker at the edge
      if (!o.tracked) { o.ready = false; o.hint = ""; return; }
      if (o.is_pinched) { o.hint = o.ready ? "READY! OPEN YOUR HAND" : "PULL YOUR ELBOW BACK"; return; }
      const pointing = image.some((h, i) => gap(world[i][0], world[i][INDEX]) > 1.45 * gap(world[i][0], world[i][INDEX_KNUCKLE])); // a straight finger
      const inside = this.fingertip && this.reach && this.center().every((c, i) => Math.abs(this.fingertip[i] - c) < this.reach[i] * 1.3);
      o.hint = !pointing ? "POINT WITH ONE FINGER" : !inside ? "POINT INSIDE THE FRAME" : this.style === "hands" ? "GRAB WITH THE OTHER HAND" : "CLOSE YOUR HAND TO GRAB";
    }

    chooseStyle(wanted, now) {
      if (!wanted || this.grip.closed) { this.wanted = null; return; } // never change in the middle of a draw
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
      this.out.aim_x = this.follow(this.aimX, (tip[0] - c[0]) / this.reach[0], dt);
      this.out.aim_y = this.follow(this.aimY, -(tip[1] - c[1]) / this.reach[1], dt);
    }

    follow(filter, value, dt) {
      const x = filter.next(value, dt), speed = Math.abs(filter.dx);
      return clamp(x + (speed > 0.5 ? filter.dx * AHEAD * Math.min(1, speed - 0.5) : 0), -1, 1);
    }

    // ---------------------------------------------------------------- power

    /** What the elbow shows: how far it is behind the shoulder (in upper arms) and how sharply it is bent (degrees). */
    readArm(wrist, palm, body, aspect) {
      if (!body) return null;
      let side = -1, best = Math.max(palm * 1.6, 0.16);
      if (this.anchor && this.anchor.arm) side = this.anchor.arm.side; // never swap arms in the middle of a draw
      else for (const s of [0, 1]) {
        const d = gap(flat(body.image[WRIST[s]], aspect), wrist);
        if (d < best) { best = d; side = s; }
      }
      if (side < 0) return null;
      const [s, e, w] = [SHOULDER, ELBOW, WRIST].map((pair) => pair[side]), at = body.image[e];
      if (body.seen[s] < 0.5 || body.seen[e] < 0.5 || at[0] < -0.02 || at[0] > 1.02 || at[1] > 1.02) return null;
      const S = body.world[s], E = body.world[e], W = body.world[w], upper = Math.max(gap(S, E), 0.05), fore = Math.max(gap(E, W), 0.05);
      const cos = ((S[0] - E[0]) * (W[0] - E[0]) + (S[1] - E[1]) * (W[1] - E[1]) + (S[2] - E[2]) * (W[2] - E[2])) / (upper * fore);
      this.arm = [body.image[s], at, body.image[w]];
      return { side, back: (E[2] - S[2]) / upper, bend: Math.acos(clamp(cos, -1, 1)) * 180 / Math.PI };
    }

    /** Power since the grab, 0 to 1 and a little beyond: the elbow going back and the hand leaving the screen add up.
        "other" counts while no elbow is in the picture: hands moving apart, or the hand moving down. */
    draw(arm, near, other, dt) {
      const a = this.anchor, away = Math.max(0, (distance(near) - distance(a.near)) / FULL_DRAW);
      if (arm && !a.arm) { a.arm = arm; a.lead = a.power; a.elbow = this.arm[1].slice(0, 2); } // also when it comes into view later: go on from here
      if (arm) {
        // Whoever starts with a bent elbow has less way to go.
        const back = (arm.back - a.arm.back) / clamp(0.75 - a.arm.back, 0.6, 1.5), bend = (a.arm.bend - arm.bend) / clamp(a.arm.bend - 40, 45, 110);
        const elbow = Math.max(back, bend, 0);
        a.power = a.lead + (Math.max(elbow, away) + 0.2 * Math.min(elbow, away)) / this.full;
      } else if (!a.arm) a.power = Math.max(away, other);
      a.peak = Math.max(a.peak, a.power);
      this.out.pull_strength = clamp(this.pull.next(clamp((a.power - 0.05) / 0.95, -0.1, 1.2), dt), 0, 1);
    }

    /** Fits 100% to this player: near their usual full draw, within reason. */
    learn() {
      const a = this.anchor;
      if (!a || !a.arm || a.lead > 0.1 || a.peak < 0.45) return;
      this.full = clamp(this.full + 0.3 * (this.full * a.peak * 0.95 - this.full), 0.6, 1.15);
    }

    grabbed(more) {
      this.anchor = Object.assign({ arm: null, power: 0, lead: 0, peak: 0, elbow: null }, more);
      this.pull.reset();
    }

    // ---------------------------------------------------------------- the two ways to play

    twoHands({ image, world }, body, aspect, now, dt) {
      const wrists = image.map((h) => flat(h[0], aspect)), open = world.map(grip);
      let front = -1, back = -1;
      if (image.length > 1) {
        front = open[0] >= open[1] ? 0 : 1;
        if (this.lastHands) { // follow each hand from picture to picture
          const straight = gap(wrists[0], this.lastHands[0]) + gap(wrists[1], this.lastHands[1]);
          const crossed = gap(wrists[1], this.lastHands[0]) + gap(wrists[0], this.lastHands[1]);
          front = straight <= crossed ? 0 : 1;
          if (!this.grip.closed && open[front] < GRIP_CLOSE && open[1 - front] > GRIP_OPEN) front = 1 - front; // the other hand is the one that grabs
        }
        back = 1 - front;
      } else if (image.length === 1 && this.grip.closed && this.lastHands) { // one hand is hidden for a moment: go on with the other
        if (gap(wrists[0], this.lastHands[0]) <= gap(wrists[0], this.lastHands[1])) front = 0; else back = 0;
      } else return false;

      this.lastHands = [front < 0 ? this.lastHands[0] : wrists[front], back < 0 ? this.lastHands[1] : wrists[back]];
      this.palm = image.reduce((sum, h) => sum + palmSize(h, aspect), 0) / image.length;
      if (front >= 0) this.setAim(image[front][INDEX], this.palm, aspect, dt);
      const before = this.grip.closed;
      if (back >= 0) {
        this.grip.update(open[back]);
        this.puller = image[back][MIDDLE_KNUCKLE].slice(0, 2);
        this.near = closeness(image[back], world[back], aspect);
      }
      const arm = this.readArm(this.lastHands[1], this.palm, body, aspect), apart = gap(this.lastHands[0], this.lastHands[1]) / this.palm;
      if (this.grip.closed) {
        if (!before || !this.anchor) this.grabbed({ apart: Math.min(apart, 3), near: this.near });
        this.draw(arm, this.near, (apart - this.anchor.apart) / 5, dt);
      } else if (!before) this.out.pull_strength = 0; // the packet that fires still carries the power
      return front >= 0 && back >= 0 || this.grip.closed && this.arm !== null;
    }

    oneHand({ image, world }, body, aspect, now, dt) {
      if (!image.length) return false;
      let i = 0;
      if (this.lastHands && image.length > 1)
        i = gap(flat(image[0][0], aspect), this.lastHands[0]) <= gap(flat(image[1][0], aspect), this.lastHands[0]) ? 0 : 1;
      const hand = image[i], knuckle = hand[MIDDLE_KNUCKLE].slice(0, 2), wrist = flat(hand[0], aspect);
      this.lastHands = [wrist, wrist];
      this.puller = knuckle;
      const palm = this.palm = palmSize(hand, aspect), near = closeness(hand, world[i], aspect), before = this.grip.closed;
      const arm = this.readArm(wrist, palm, body, aspect);
      if (this.grip.update(grip(world[i]))) {
        if (!before || !this.anchor) {
          // Closing the fingers drags the fingertip down, so take the aim from just before.
          const steady = this.recent.filter((t) => t[0] <= now - 0.18).pop();
          this.grabbed({ at: knuckle, aim: steady ? [steady[1], steady[2]] : [this.out.aim_x, this.out.aim_y], palm, near });
        }
        const a = this.anchor;
        this.fingertip = [hand[INDEX][0], hand[INDEX][1]];
        this.out.aim_x = clamp(this.aimX.next(a.aim[0] - (knuckle[0] - a.at[0]) * aspect / a.palm * 0.25, dt), -1, 1); // like a real sling
        this.out.aim_y = clamp(this.aimY.next(a.aim[1], dt), -1, 1);
        this.draw(arm, near, (knuckle[1] - a.at[1]) / a.palm / 2, dt);
        return true;
      }
      if (before) return true; // the packet that fires keeps the aim and the power of the draw
      this.setAim(hand[INDEX], palm, aspect, dt);
      this.recent.push([now, this.out.aim_x, this.out.aim_y]);
      if (this.recent.length > 40) this.recent.shift();
      this.out.pull_strength = 0;
      return true;
    }

    recenter() { if (this.fingertip && this.style) this.centers[this.style] = this.fingertip.slice(); }
  }

  // ------------------------------------------------------------------ camera and models

  const folder = new URL("./", document.currentScript.src).href;
  const video = document.createElement("video");
  video.muted = video.playsInline = true;
  const shot = document.createElement("canvas"), ink = shot.getContext("2d");

  // Each runs in a worker of its own. Where the processor has room, two take turns with the hands, which doubles the rate.
  // An elbow moves more slowly than a finger: 22 looks a second are plenty.
  const eyes = { hands: { every: 0 }, again: { every: 0 }, body: { every: 0.045 } };
  const roomy = (navigator.hardwareConcurrency || 4) >= 8;
  let broken = false, running = false, turn = 0, opening = false, stream = null, camera = 0, tried = false;
  let sling = new Sling(), inbox = [], fps = 0, last = 0, lastCheck = 0, light = 0.5, stamp = 1, retryAt = 0;
  let picture = false, fresh = false, shown = -1, handed = -1, body = null, bodyAt = 0;
  let hands = { image: [], world: [] }, handsAt = 0, earlier = null, trails = { tip: [], pull: [] };

  const push = (packet) => { inbox.push(JSON.stringify(packet)); if (inbox.length > 120) inbox.shift(); };
  const tell = (status) => push({ tracked: false, status });

  function wake(kind) {
    const eye = eyes[kind];
    if (eye.worker) return;
    eye.ready = eye.busy = false;
    eye.seen = -1;
    eye.next = 0;
    const lost = () => { // the files did not load, or this browser cannot run them
      if (eye.worker) eye.worker.terminate();
      eye.worker = null;
      eye.ready = eye.busy = false;
      if (kind === "hands") broken = true; // the mouse still works; without the body model the hands alone set the power
    };
    eye.worker = new Worker(folder + "worker.js");
    eye.worker.onmessage = ({ data }) => {
      if (data.ready) { eye.ready = true; if (kind === "hands") wake("body"); else if (kind === "body" && roomy) wake("again"); return; }
      if (data.failed) { lost(); return; }
      eye.busy = false;
      eye.cost = data.cost;
      if (!running || !stream) return;
      if (kind !== "body") digest(data);
      else { body = data.image.length ? { image: data.image[0], world: data.world[0], seen: data.seen[0] } : null; bodyAt = data.taken; }
    };
    eye.worker.onerror = lost;
    eye.worker.postMessage({ load: kind === "body" ? "body" : "hands" });
  }

  /** Gives the newest camera picture to a worker that has nothing to do. */
  function look(eye, now) {
    if (!eye.ready || eye.busy || now < eye.next || video.currentTime === eye.seen) return false;
    eye.busy = true;
    eye.seen = video.currentTime;
    eye.next = now + eye.every;
    const send = (frame) => {
      if (!eye.worker) { frame.close(); return; }
      eye.worker.postMessage({ frame, taken: now, stamp: (stamp = Math.max(stamp + 1, Math.round(now * 1000))) }, [frame]);
    };
    const skip = () => { eye.busy = false; };
    try { // a video frame can be read without the graphics card; other browsers get a small copy
      if (window.VideoFrame) send(new VideoFrame(video, { timestamp: Math.round(now * 1e6) }));
      else createImageBitmap(video, { resizeWidth: 640, resizeHeight: Math.round(640 * video.videoHeight / video.videoWidth) }).then(send, skip);
    } catch (error) { skip(); }
    return true;
  }

  async function open() {
    const mine = ++turn;
    close();
    opening = true;
    try {
      const wish = { width: { ideal: 640 }, height: { ideal: 360 }, frameRate: { ideal: 30 } };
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
    body = earlier = null;
    hands = { image: [], world: [] };
    trails = { tip: [], pull: [] };
  }

  /** After a refusal only a fresh permission helps, so ask again only if the browser would not nag. */
  async function listen() {
    try {
      const state = navigator.permissions && (await navigator.permissions.query({ name: "camera" })).state;
      if (state === "denied" || state === "prompt" && tried) return;
    } catch (error) { if (tried) return; }
    tried = true;
    if (running && !stream && !opening) open();
  }

  function beat() {
    if (!running) return;
    requestAnimationFrame(beat);
    const now = performance.now() / 1000;
    if (now - lastCheck > 0.25) {
      lastCheck = now;
      if (broken) tell("no_model");
      else if (opening || stream && !eyes.hands.ready) tell("starting");
      else if (!stream) {
        tell("no_camera");
        if (now > retryAt) { retryAt = now + 4; listen(); }
      }
    }
    if (!stream || video.readyState < 2) return;
    if (video.currentTime !== handed && (look(eyes.hands, now) || look(eyes.again, now))) handed = video.currentTime;
    look(eyes.body, now);
    if (video.currentTime !== shown) { shown = video.currentTime; draw(now); } // every camera picture, however long the tracking takes
  }

  function digest(data) {
    if (data.taken <= last) return; // overtaken by the other worker
    const dt = clamp(data.taken - last, 0.001, 0.2);
    last = data.taken;
    fps += 0.1 * (1 / dt - fps);
    light = data.level;
    earlier = { hands, at: handsAt };
    hands = { image: data.image, world: data.world };
    handsAt = data.taken;
    const out = sling.update(hands, body && data.taken - bodyAt < 0.35 ? body : null, data.aspect, data.taken, dt);
    push(Object.assign({}, out, { status: light < 0.025 ? "dark" : "ok", fps: Math.round(fps) }));
    const mark = (trail, p) => { if (out.tracked && p) trail.push([data.taken, p[0], p[1]]); };
    if (sling.style !== "solo" || !out.is_pinched) mark(trails.tip, sling.fingertip);
    if (out.is_pinched) mark(trails.pull, sling.arm ? sling.arm[1] : sling.puller);
  }

  // ------------------------------------------------------------------ the picture in the game's camera panel

  const WRONG = "#FF3B3B", RIGHT = "#35F26B"; // red until the player is in the right position to shoot

  function draw(now) {
    const w = VIEW_WIDTH, h = Math.max(2, Math.round(VIEW_WIDTH * video.videoHeight / video.videoWidth / 2) * 2);
    if (shot.width !== w || shot.height !== h) { shot.width = w; shot.height = h; }
    ink.setTransform(-1, 0, 0, 1, w, 0);
    if (light > 0.02 && light < 0.35) ink.filter = "brightness(" + clamp(0.4 / Math.max(light, 0.08), 1, 3) + ")"; // lifts dim rooms
    ink.drawImage(video, 0, 0, w, h);
    ink.filter = "none";
    ink.setTransform(1, 0, 0, 1, 0, 0);
    ink.lineCap = ink.lineJoin = "round";
    picture = fresh = true;

    const out = sling.out, age = clamp(now - handsAt, 0, 0.1), px = (p) => [p[0] * w, p[1] * h];
    if (now - handsAt < 0.4) for (const hand of hands.image) drawHand(hand, drift(hand, age), w, h);
    const color = out.ready ? RIGHT : WRONG;
    drawTrail(trails.tip, now, w, h, color);
    drawTrail(trails.pull, now, w, h, color);
    if (!out.tracked || !sling.reach) return;

    if (sling.arm) { // the pulling arm, as warm as the power it gives
      const points = sling.arm.map(px), start = out.is_pinched && sling.anchor && sling.anchor.elbow;
      line(points, 11, color, 0.28);
      line(points, 4, color, 0.95);
      if (start) { // where the elbow was at the grab, and how far it has come since
        ink.setLineDash([5, 6]);
        line([px(start), points[1]], 2.5, "#FFFFFF", 0.9);
        ink.setLineDash([]);
        ring(px(start), 6, "#FFFFFF", 2);
      }
      dot(points[1], 6, color);
      if (out.is_pinched) meter(points[1], out.pull_strength, color);
    } else if (out.is_pinched && sling.puller) meter(px(sling.puller), out.pull_strength, color);

    if (!sling.fingertip || sling.style === "solo" && out.is_pinched) return;
    const c = sling.center(), tip = px(sling.fingertip);
    corners((c[0] - sling.reach[0]) * w, (c[1] - sling.reach[1]) * h, sling.reach[0] * 2 * w, sling.reach[1] * 2 * h, color);
    if (out.is_pinched && sling.puller) line([tip, px(sling.puller)], 3, color, 0.85); // the rubber band
    ring(tip, 9, color, 3);
    dot(tip, 3, "#FFFFFF");
  }

  /** The picture on show is newer than the one the hand was found in: move the hand along the way it was going. */
  function drift(hand, age) {
    const dt = earlier ? handsAt - earlier.at : 0;
    if (dt > 0.15 || dt < 0.005) return [0, 0];
    const before = earlier.hands.image.reduce((best, h) => !best || gap(h[0], hand[0]) < gap(best[0], hand[0]) ? h : best, null);
    if (!before || gap(before[0], hand[0]) > 0.2) return [0, 0];
    return [0, 1].map((i) => (hand[MIDDLE_KNUCKLE][i] - before[MIDDLE_KNUCKLE][i]) / dt * age * 0.8);
  }

  function drawHand(hand, [dx, dy], w, h) {
    ink.beginPath();
    for (const [a, b] of BONES) { ink.moveTo((hand[a][0] + dx) * w, (hand[a][1] + dy) * h); ink.lineTo((hand[b][0] + dx) * w, (hand[b][1] + dy) * h); }
    ink.lineWidth = 2;
    ink.strokeStyle = "#5AE66EDD";
    ink.stroke();
    ink.fillStyle = "#FFFFFF";
    ink.beginPath();
    for (const p of hand) { const x = (p[0] + dx) * w, y = (p[1] + dy) * h; ink.moveTo(x + 2, y); ink.arc(x, y, 2, 0, 7); }
    ink.fill();
  }

  /** The line of movement: a glowing ribbon that thins out and fades with age. */
  function drawTrail(trail, now, w, h, color) {
    while (trail.length && now - trail[0][0] > TRAIL) trail.shift();
    ink.strokeStyle = color;
    for (const [wide, strength] of [[11, 0.22], [4, 0.95]])
      for (let i = 1; i < trail.length; i++) {
        const a = trail[i - 1], b = trail[i];
        if (b[0] - a[0] > 0.25 || Math.hypot(b[1] - a[1], b[2] - a[2]) > 0.3) continue; // another hand, or it was lost in between
        const young = clamp(1 - (now - b[0]) / TRAIL, 0, 1);
        ink.globalAlpha = strength * young;
        ink.lineWidth = 1 + wide * young;
        ink.beginPath();
        ink.moveTo(a[1] * w, a[2] * h);
        ink.lineTo(b[1] * w, b[2] * h);
        ink.stroke();
      }
    ink.globalAlpha = 1;
  }

  function line(points, width, color, alpha) {
    ink.globalAlpha = alpha;
    ink.lineWidth = width;
    ink.strokeStyle = color;
    ink.beginPath();
    points.forEach((p, i) => i ? ink.lineTo(p[0], p[1]) : ink.moveTo(p[0], p[1]));
    ink.stroke();
    ink.globalAlpha = 1;
  }

  function ring(p, radius, color, width) { ink.lineWidth = width; ink.strokeStyle = color; ink.beginPath(); ink.arc(p[0], p[1], radius, 0, 7); ink.stroke(); }
  function dot(p, radius, color) { ink.fillStyle = color; ink.beginPath(); ink.arc(p[0], p[1], radius, 0, 7); ink.fill(); }

  function meter(p, power, color) {
    ring(p, 17, "#0008", 7);
    ink.lineWidth = 5;
    ink.strokeStyle = color;
    ink.beginPath();
    ink.arc(p[0], p[1], 17, -Math.PI / 2, -Math.PI / 2 + Math.PI * 2 * Math.max(power, 0.01));
    ink.stroke();
  }

  function corners(x, y, w, h, color) {
    for (const [cx, cy, sx, sy] of [[x, y, 14, 14], [x + w, y, -14, 14], [x, y + h, 14, -14], [x + w, y + h, -14, -14]])
      line([[cx + sx, cy], [cx, cy], [cx, cy + sy]], 2.5, color, 0.9);
  }

  window.FuriousHands = {
    start() {
      if (running) return;
      running = true;
      tried = broken = false;
      light = 0.5;
      inbox = [];
      sling = new Sling();
      wake("hands");
      open();
      requestAnimationFrame(beat);
    },
    stop() { running = opening = false; turn++; close(); inbox = []; },
    next() { camera++; tried = false; if (running) open(); },
    center() { sling.recenter(); },
    read() { return inbox.shift() || ""; },
    /** The panel's picture; with onlyNew only if it changed. */
    view(onlyNew) {
      if (!picture || onlyNew && !fresh) return null;
      if (onlyNew) fresh = false;
      return shot;
    },
    test: { Sling, eyes },
  };
})();
