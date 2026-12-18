"""FURIOUS FUEL webcam tracker: turns your hands into the slingshot.

The game starts this by itself. To run it alone (Windows), double-click start_tracker.bat, or:
    python -m venv .venv
    .venv\\Scripts\\python -m pip install -r requirements.txt
    .venv\\Scripts\\python tracker.py

Works with a laptop's built-in camera or a desktop USB webcam. The first camera that delivers a picture is used,
an unplugged camera is picked up again when it returns, and slow computers move to a lighter body model.

Three ways to play, chosen automatically from what the camera can see:
    bow    both arms visible: point with the front hand, pinch and pull back with the other
    hands  close to a laptop, only two hands visible: point with one, pinch and pull away with the other
    solo   one hand: point with the index finger, pinch, pull down, open the fingers

Everything stays on this computer. UDP on 127.0.0.1 only:
    tracker -> game  {"aim_x": -1..1, "aim_y": -1..1, "pull_strength": 0..1, "is_pinched": bool, "tracked": bool,
                      "status": "ok" | "starting" | "no_camera" | "dark", "style": "bow" | "hands" | "solo", "fps": n}
    game -> tracker  {"hello": 1, "cmd": "" | "camera" | "center"}
    tracker -> game  b"FFCAM1" + JPEG, only to a game that said hello in the last 3 seconds

Keys in the preview window:
    V  switch to the next camera            C  centre the aim on where your pointing finger is now
    N  set the current stance as 0% pull    M  set it as 100% pull (optional: both are learned as you play)
    F  switch the front hand: auto / left / right
    Q or Esc  quit
"""
from __future__ import annotations

import argparse
import hashlib
import http.client
import json
import logging
import logging.handlers
import math
import os
import socket
import sys
import tempfile
import time
import urllib.request
from collections import deque
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from threading import Condition, Thread

os.environ.setdefault("OPENCV_LOG_LEVEL", "SILENT")  # searching for cameras is noisy
import cv2
import mediapipe as mp
import numpy as np
from mediapipe.tasks.python import BaseOptions, vision

if getattr(sys, "frozen", False):  # the packed program lives in tracker/app and needs neither Python nor the internet
    HERE = Path(sys.executable).resolve().parent.parent
else:
    HERE = Path(__file__).resolve().parent
MODEL_DIR = HERE / "models"
SETTINGS = HERE / "settings.json"
MODEL_ROOT = "https://storage.googleapis.com/mediapipe-models/"
# Address and accepted SHA-256 checksums. A file that does not match is deleted and never loaded.
MODELS = {
    "pose_landmarker_lite.task": ("pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task",
                                  {"59929e1d1ee95287735ddd833b19cf4ac46d29bc7afddbbf6753c459690d574a"}),
    "pose_landmarker_full.task": ("pose_landmarker/pose_landmarker_full/float16/1/pose_landmarker_full.task",
                                  {"5134a3aad27a58b93da0088d431f366da362b44e3ccfbe3462b3827a839011b1",
                                   "4eaa5eb7a98365221087693fcc286334cf0858e2eb6e15b506aa4a7ecdcec4ad"}),
    "hand_landmarker.task": ("hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task",
                             {"fbc2a30080c3c557093b5ddfc334698132eb341044ccee322ccf8bcf3607cde1"}),
}
log = logging.getLogger("tracker")
WINDOW = "Slingshot Tracker"

# Pose landmark indices as (left, right). The input is mirrored, so "left" is the person's right side.
SHOULDER, ELBOW, WRIST, HIP = (11, 12), (13, 14), (15, 16), (23, 24)
POSE_BONES = [(11, 12), (11, 13), (13, 15), (12, 14), (14, 16), (11, 23), (12, 24), (23, 24)]
HAND_BONES = [(0, 1), (1, 2), (2, 3), (3, 4), (0, 5), (5, 6), (6, 7), (7, 8), (5, 9), (9, 10), (10, 11), (11, 12),
              (9, 13), (13, 14), (14, 15), (15, 16), (13, 17), (17, 18), (18, 19), (19, 20), (0, 17)]
THUMB_TIP, INDEX_TIP, MIDDLE_TIP, INDEX_KNUCKLE, MIDDLE_KNUCKLE, PINKY_KNUCKLE = 4, 8, 12, 5, 9, 17

PINCH_CLOSE, PINCH_OPEN = 0.38, 0.58  # fingertip gap / palm length, with hysteresis
PINCH_FRAMES = 2                      # frames a change must last, which rejects single-frame glitches
LOST_GRACE = 0.4                      # seconds a pose is held when a hand drops out (fast moves blur)

PORTS = 4                             # the game listens on the first free port from --port upward
LOCK_PORT = 5070                      # held while running, so two trackers never fight over the camera
STYLE_DELAY = 0.5                     # seconds another way of playing must be visible before switching to it
VIEW_SIZE = (384, 216)                # picture sent to the game's camera panel
VIEW_MAGIC = b"FFCAM1"

CYAN, ORANGE, GREEN, RED, WHITE, DARK = (255, 220, 60), (40, 150, 255), (110, 230, 90), (70, 70, 240), (255, 255, 255), (45, 25, 35)


class OneEuro:
    """One Euro filter: heavy smoothing when still, little lag when moving (Casiez et al., 2012)."""

    def __init__(self, min_cutoff: float, beta: float, d_cutoff: float = 1.0):
        self.min_cutoff, self.beta, self.d_cutoff = min_cutoff, beta, d_cutoff
        self.reset()

    def reset(self) -> None:
        self.x = None
        self.dx = 0.0

    @staticmethod
    def _alpha(cutoff: float, dt: float) -> float:
        return 1.0 / (1.0 + 1.0 / (2 * math.pi * cutoff * dt))

    def __call__(self, value: float, dt: float) -> float:
        if self.x is None:
            self.x = value
            return value
        self.dx += self._alpha(self.d_cutoff, dt) * ((value - self.x) / dt - self.dx)
        self.x += self._alpha(self.min_cutoff + self.beta * abs(self.dx), dt) * (value - self.x)
        return self.x


class PinchDetector:
    """Debounced pinch state with hysteresis."""

    def __init__(self):
        self.pinched = False
        self._pending = 0

    def update(self, ratio: float) -> bool:
        wants_change = ratio > PINCH_OPEN if self.pinched else ratio < PINCH_CLOSE
        self._pending = self._pending + 1 if wants_change else 0
        if self._pending >= PINCH_FRAMES:
            self.pinched = not self.pinched
            self._pending = 0
        return self.pinched


def clamp(v: float, lo: float, hi: float) -> float:
    return max(lo, min(hi, v))


def points(landmarks) -> np.ndarray:
    return np.array([(p.x, p.y, p.z) for p in landmarks], dtype=float)


def gap(a: np.ndarray, b: np.ndarray) -> float:
    return float(np.linalg.norm(a - b))


def checksum(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def ensure_models() -> dict[str, bytes]:
    """The models come with the game. Only a missing or damaged file is downloaded."""
    try:
        return _read_models()
    except (OSError, http.client.HTTPException) as e:
        raise RuntimeError(f"A hand tracking file is missing and could not be downloaded: {e}") from e


def _read_models() -> dict[str, bytes]:
    MODEL_DIR.mkdir(exist_ok=True)
    loaded = {}
    for name, (address, sums) in MODELS.items():
        path = MODEL_DIR / name
        if path.exists() and checksum(path) not in sums:
            log.warning("%s is damaged; downloading it again.", name)
            path.unlink()
        if not path.exists():
            log.info("Downloading %s ...", name)
            partial = path.with_suffix(".part")
            with urllib.request.urlopen(MODEL_ROOT + address, timeout=30) as reply, open(partial, "wb") as out:
                while chunk := reply.read(1 << 16):
                    out.write(chunk)
            if checksum(partial) not in sums:
                partial.unlink()
                raise RuntimeError(f"{name} did not match its checksum and was thrown away.")
            partial.replace(path)
        loaded[name] = path.read_bytes()  # handed over as data: the library cannot open every folder name
    return loaded


def load_settings() -> dict:
    try:
        data = json.loads(SETTINGS.read_text(encoding="utf-8"))
        return data if isinstance(data, dict) else {}
    except (OSError, ValueError):
        return {}


def palm_size(hand: np.ndarray, scale: np.ndarray) -> float:
    """Palm length in picture heights. The wider of two spans, so a hand pointing at the camera does not shrink."""
    p = hand[:, :2] * scale
    return max(gap(p[0], p[MIDDLE_KNUCKLE]), gap(p[INDEX_KNUCKLE], p[PINKY_KNUCKLE]) * 1.25, 0.02)


def pinch_gap(world: np.ndarray) -> float:
    """Thumb-to-finger gap in palm lengths. The middle finger counts too, except while the index finger points:
    a pointing hand rests its thumb on the curled middle finger, which is not a pinch."""
    tips = gap(world[THUMB_TIP], world[INDEX_TIP])
    pointing = gap(world[0], world[INDEX_TIP]) > 1.5 * gap(world[0], world[INDEX_KNUCKLE])
    if not pointing:
        tips = min(tips, gap(world[THUMB_TIP], world[MIDDLE_TIP]))
    return tips / max(gap(world[0], world[MIDDLE_KNUCKLE]), 1e-4)


class BowTracker:
    """Turns pose and hand landmarks into aim, pull and pinch."""

    def __init__(self, args):
        self.front_mode = args.front
        self.pull_range = [0.65 if args.pull_min is None else args.pull_min, 1.45 if args.pull_max is None else args.pull_max]
        self.learn = args.pull_min is None and args.pull_max is None  # N, M or the options switch learning off
        self.draw_start = self.draw_peak = 0.0
        self.style = None   # "bow", "hands" or "solo"
        self._wanted, self._wanted_since = None, 0.0
        self.centers = {}   # per style: the fingertip position that means "aim at the middle of the fort"
        self.fingertip = None
        self.reach = None   # how far the fingertip travels from the centre to the edge of the aiming area
        self.last_hands = None  # (pointing wrist, pulling wrist) in the previous frame
        self.grab = 0.0
        self.anchor = None      # one-handed play: where the pinch started and the aim at that moment
        self.trail = deque(maxlen=30)  # recent (time, aim), to undo the jerk of pinching
        self.front = 0      # index into the (left, right) pairs above
        self.arm_length = None
        self.aim_filters = OneEuro(1.1, 2.5), OneEuro(1.1, 2.5)
        self.pull_filter = OneEuro(1.4, 1.2)
        self.pinch = PinchDetector()
        self.last_seen = -99.0
        self.steady_since = None
        self.draw_ratio = 0.0
        self.pinch_ratio = 1.0
        self.out = dict(aim_x=0.0, aim_y=0.0, pull_strength=0.0, is_pinched=False, tracked=False, style="")

    @property
    def center(self):
        return self.centers.get(self.style)

    def update(self, pose_result, hands: HandSet, aspect: float, now: float, dt: float) -> dict:
        seen = self._measure(pose_result, hands, np.array([aspect, 1.0]), now, dt)
        if seen:
            self.last_seen = now
            self.steady_since = self.steady_since or now
            if self.center is None and now - self.steady_since > 1.0:
                self.recenter()
        else:
            self.steady_since = None
        tracked = now - self.last_seen < LOST_GRACE
        if not tracked:
            # The game treats tracked=false as "cancel", so losing a hand never fires the bird.
            self._forget()
        self.out.update(is_pinched=self.pinch.pinched, tracked=tracked, style=self.style or "")
        return self.out

    def _forget(self) -> None:
        self.pinch = PinchDetector()
        self.anchor = self.last_hands = None
        self.trail.clear()
        for f in (*self.aim_filters, self.pull_filter):
            f.reset()

    def _measure(self, pose_result, found: HandSet, scale: np.ndarray, now: float, dt: float) -> bool:
        body = pose_result.pose_landmarks[0] if pose_result.pose_landmarks else None
        self._choose_style(self._possible_style(pose_result, found), now)
        if self.style == "bow":
            return body is not None and bool(found.image) and self._measure_bow(points(body), points(pose_result.pose_world_landmarks[0]), found, scale, dt)
        if self.style == "hands":
            return len(found.image) >= 2 and self._measure_hands(found, scale, dt)
        if self.style == "solo":
            return len(found.image) >= 1 and self._measure_solo(found, scale, now, dt)
        return False

    def _possible_style(self, pose_result, found: HandSet):
        if pose_result.pose_landmarks:
            body, world = pose_result.pose_landmarks[0], pose_result.pose_world_landmarks[0]
            inside = all(-0.02 < body[WRIST[s]].x < 1.02 and -0.02 < body[WRIST[s]].y < 1.02 for s in (0, 1))
            solid = all(body[i].visibility > 0.4 for pair in (SHOULDER, ELBOW) for i in pair)
            raised = all(world[WRIST[s]].y < world[HIP[s]].y - 0.12 for s in (0, 1))  # y points down
            if inside and solid and raised and found.image:
                return "bow"
        return ("solo" if len(found.image) == 1 else "hands") if found.image else None

    def _choose_style(self, wanted, now: float) -> None:
        if wanted is None or self.pinch.pinched:  # never change in the middle of a draw
            self._wanted = None
            return
        if wanted != self._wanted:
            self._wanted, self._wanted_since = wanted, now
        if wanted != self.style and (self.style is None or now - self._wanted_since > STYLE_DELAY):
            self.style = wanted
            self.reach = None
            self.steady_since = None
            self._forget()

    def aim_center(self) -> np.ndarray:
        """The whole aiming area must lie inside the picture, whatever the player chose as the centre."""
        center = self.center if self.center is not None else np.array([0.5, 0.47])
        return np.clip(center, self.reach + 0.03, 0.97 - self.reach)

    def _set_aim(self, fingertip: np.ndarray, reach: np.ndarray, dt: float) -> None:
        self.fingertip = fingertip.copy()
        self.reach = reach if self.reach is None else self.reach + 0.05 * (reach - self.reach)
        raw = (fingertip - self.aim_center()) / self.reach
        self.out["aim_x"] = clamp(self.aim_filters[0](float(raw[0]), dt), -1, 1)
        self.out["aim_y"] = clamp(self.aim_filters[1](float(-raw[1]), dt), -1, 1)

    def _set_pull(self, value: float, dt: float) -> None:
        self.out["pull_strength"] = clamp(self.pull_filter(clamp(value, -0.2, 1.3), dt), 0, 1)

    def _measure_hands(self, found: HandSet, scale: np.ndarray, dt: float) -> bool:
        """Two hands close to the camera: the open, pointing hand aims; the pinching hand pulls away from it."""
        wrists = [h[0, :2] * scale for h in found.image[:2]]
        ratios = [pinch_gap(w) for w in found.world[:2]]
        if self.last_hands is not None:  # follow each hand from frame to frame
            straight = gap(wrists[0], self.last_hands[0]) + gap(wrists[1], self.last_hands[1])
            crossed = gap(wrists[1], self.last_hands[0]) + gap(wrists[0], self.last_hands[1])
            front = 0 if straight <= crossed else 1
            if not self.pinch.pinched and ratios[front] < PINCH_CLOSE and ratios[1 - front] > PINCH_OPEN:
                front = 1 - front  # the other hand is the one pinching
        else:
            front = 0 if ratios[0] >= ratios[1] else 1
        back = 1 - front
        self.last_hands = wrists[front], wrists[back]
        palm = (palm_size(found.image[0], scale) + palm_size(found.image[1], scale)) / 2
        reach = clamp(palm * 1.5, 0.14, 0.28)
        self._set_aim(found.image[front][INDEX_TIP, :2], np.array([reach / scale[0] * 1.25, reach]), dt)
        apart = gap(wrists[0], wrists[1]) / palm
        was_pinched = self.pinch.pinched
        self.pinch_ratio = ratios[back]
        self.pinch.update(self.pinch_ratio)
        if self.pinch.pinched and not was_pinched:
            self.grab = min(apart, 3.0)
        self.draw_ratio = apart
        self._set_pull((apart - self.grab) / 3.0 if self.pinch.pinched else 0.0, dt)
        return True

    def _measure_solo(self, found: HandSet, scale: np.ndarray, now: float, dt: float) -> bool:
        """One hand: point to aim, pinch to grab, pull down to draw, open to fire."""
        i = 0
        if self.last_hands is not None and len(found.image) > 1:
            i = min(range(len(found.image)), key=lambda k: gap(found.image[k][0, :2] * scale, self.last_hands[0]))
        hand, world = found.image[i], found.world[i]
        knuckle = hand[MIDDLE_KNUCKLE, :2].copy()
        self.last_hands = hand[0, :2] * scale, hand[0, :2] * scale
        palm = palm_size(hand, scale)
        was_pinched = self.pinch.pinched
        self.pinch_ratio = pinch_gap(world)
        self.pinch.update(self.pinch_ratio)
        if self.pinch.pinched:
            if not was_pinched or self.anchor is None:
                # Closing the fingers drags the fingertip down, so take the aim from just before.
                before = [a for t, a in self.trail if t <= now - 0.18]
                self.anchor = knuckle, before[-1] if before else (self.out["aim_x"], self.out["aim_y"]), palm
            start, aim, size = self.anchor
            moved = (knuckle - start) * scale / size
            self.fingertip = hand[INDEX_TIP, :2].copy()
            self.out["aim_x"] = clamp(self.aim_filters[0](aim[0] - float(moved[0]) * 0.25, dt), -1, 1)  # like a real sling
            self.out["aim_y"] = clamp(self.aim_filters[1](aim[1], dt), -1, 1)
            self.draw_ratio = float(moved[1])
            self._set_pull(self.draw_ratio / 1.7, dt)
            return True
        self.anchor = None
        reach = clamp(palm * 1.5, 0.14, 0.28)
        self._set_aim(hand[INDEX_TIP, :2], np.array([reach / scale[0] * 1.25, reach]), dt)
        self.trail.append((now, (self.out["aim_x"], self.out["aim_y"])))
        self.draw_ratio = 0.0
        self._set_pull(0.0, dt)
        return True

    def _measure_bow(self, image: np.ndarray, world: np.ndarray, found: HandSet, scale: np.ndarray, dt: float) -> bool:
        self._pick_front(world)
        front, back = self.front, 1 - self.front

        # Match hands to wrists by distance: steadier than the left/right label, which can flip.
        hands, worlds = found.image, found.world
        cost = [[gap(h[0, :2] * scale, image[WRIST[s], :2] * scale) for s in (front, back)] for h in hands]
        best = min(range(len(hands)), key=lambda i: cost[i][1])
        back_hand = best if cost[best][1] < 0.25 else None
        others = [i for i in range(len(hands)) if i != back_hand]
        front_hand = min(others, key=lambda i: cost[i][0]) if others else None
        if front_hand is not None and cost[front_hand][0] > 0.25:
            front_hand = None

        # The pose model also has index fingertips (19, 20): a fallback for a hidden front hand.
        fingertip = hands[front_hand][INDEX_TIP, :2] if front_hand is not None else image[19 + front, :2]
        # Arm movement looks smaller from further away, so the aiming area follows the shoulders' size.
        shoulders = gap(image[SHOULDER[0], :2] * scale, image[SHOULDER[1], :2] * scale)
        reach = clamp(shoulders * 0.75, 0.15, 0.27)
        self._set_aim(fingertip, np.array([reach / scale[0] * 1.45, reach]), dt)

        # Draw length: front wrist to back elbow and back wrist, relative to the person's own arm length.
        arm = sum(gap(world[SHOULDER[s]], world[ELBOW[s]]) + gap(world[ELBOW[s]], world[WRIST[s]]) for s in (0, 1)) / 2
        self.arm_length = arm if self.arm_length is None else self.arm_length + 0.05 * (arm - self.arm_length)
        draw = 0.5 * (gap(world[WRIST[front]], world[ELBOW[back]]) + gap(world[WRIST[front]], world[WRIST[back]]))
        self.draw_ratio = draw / max(self.arm_length, 0.1)
        lo, hi = self.pull_range
        self._set_pull((self.draw_ratio - lo) / (hi - lo), dt)

        if back_hand is None:
            return False
        was_pinched = self.pinch.pinched
        self.pinch_ratio = pinch_gap(worlds[back_hand])
        self.pinch.update(self.pinch_ratio)
        if self.learn:
            self._learn_range(was_pinched)
        return True

    def _learn_range(self, was_pinched: bool) -> None:
        """Fits 0% and 100% to this person: 0% near where they grab the string, 100% near their usual full draw."""
        if not self.pinch.pinched and not was_pinched:
            return
        if not was_pinched:  # grabbed
            self.draw_start = self.draw_peak = self.draw_ratio
            self.pull_range[0] += 0.5 * (clamp(self.draw_ratio + 0.05, 0.35, 0.95) - self.pull_range[0])
        self.draw_peak = max(self.draw_peak, self.draw_ratio)
        if not self.pinch.pinched and self.draw_peak - self.draw_start > 0.25:  # released after a real draw
            peak = self.draw_peak - 0.04  # so 100% is reachable without straining
            self.pull_range[1] += 0.6 * (peak - self.pull_range[1])
        self.pull_range[1] = max(self.pull_range[1], self.pull_range[0] + 0.35)

    def _pick_front(self, world: np.ndarray) -> None:
        if self.front_mode != "auto":
            self.front = 1 if self.front_mode == "left" else 0  # the mirrored image swaps sides
            return
        if self.pinch.pinched:
            return  # never swap hands in the middle of a draw
        reach = [gap(world[SHOULDER[s]], world[WRIST[s]]) for s in (0, 1)]
        if reach[1 - self.front] > reach[self.front] * 1.25:  # the straighter arm aims
            self.front = 1 - self.front

    def recenter(self) -> None:
        if self.fingertip is not None and self.style:
            self.centers[self.style] = self.fingertip.copy()

    def calibrate_pull(self, end: int) -> None:
        self.learn = False
        self.pull_range[end] = self.draw_ratio
        if self.pull_range[1] - self.pull_range[0] < 0.2:  # keep a usable range
            self.pull_range[1 - end] = self.draw_ratio + (0.2 if end == 0 else -0.2)
        log.info("Pull range: %.2f to %.2f (reuse with --pull-min and --pull-max)", *self.pull_range)


class Camera:
    """Finds, reads and re-finds a webcam on its own thread, and always hands out the newest picture."""

    MAX_INDEX = 5
    RETRY = 3.0  # seconds between searches while no camera is available

    def __init__(self, source: str, size: tuple[int, int], remembered):
        self.source, self.size = source, size
        self.index = remembered if isinstance(remembered, int) and 0 <= remembered < self.MAX_INDEX else 0
        self.frame, self.count, self.status = None, 0, "starting"
        self.finished = False  # a video file has ended
        self.ready = Condition()
        self._skip = self._stop = False
        self._thread = Thread(target=self._run, daemon=True)
        self._thread.start()

    # -- called from the main thread

    def wait(self, seen: int, timeout: float = 0.5):
        with self.ready:
            self.ready.wait_for(lambda: self.count != seen or self.finished, timeout=timeout)
            return self.frame, self.count

    def next(self) -> None:
        self._skip = True

    def stop(self) -> None:
        self._stop = True
        self._thread.join(timeout=3)

    # -- camera thread

    def _run(self) -> None:
        file = self.source != "auto" and not self.source.isdigit()
        while not self._stop:
            cap = None
            try:
                cap = cv2.VideoCapture(self.source) if file else self._find()
                if cap is None:
                    self.status = "no_camera"
                    self._pause(self.RETRY)
                    continue
                self._read(cap, 1 / (cap.get(cv2.CAP_PROP_FPS) or 30) if file else 0.0)
            except Exception:  # a driver fault must not end the game session
                log.exception("Camera error")
                self._pause(self.RETRY)
            finally:
                if cap is not None:
                    cap.release()
            if file:
                with self.ready:
                    self.finished = True
                    self.ready.notify_all()
                return

    def _pause(self, seconds: float) -> None:
        end = time.monotonic() + seconds
        while not self._stop and not self._skip and time.monotonic() < end:
            time.sleep(0.05)

    def _read(self, cap, pace: float) -> None:
        misses = 0
        while not self._stop:
            if self._skip:
                self._skip = False
                self.index = (self.index + 1) % self.MAX_INDEX
                self.status = "starting"
                return
            if pace:
                time.sleep(pace)
            ok, frame = cap.read()
            if ok and frame is not None:
                misses = 0
                with self.ready:
                    self.frame, self.count, self.status = frame, self.count + 1, "ok"
                    self.ready.notify_all()
                continue
            misses += 1
            if pace or misses > 40:
                log.warning("The camera stopped sending pictures; looking for it again.")
                self.status = "starting"
                return
            time.sleep(0.025)

    def _find(self):
        self._skip = False
        if self.source.isdigit():
            return self._open(int(self.source), allow_dark=True)
        order = [(self.index + i) % self.MAX_INDEX for i in range(self.MAX_INDEX)]
        for allow_dark in (False, True):  # a black picture is a covered lens or a dead virtual camera: last resort
            for index in order:
                if self._stop:
                    return None
                cap = self._open(index, allow_dark)
                if cap is not None:
                    self.index = index
                    return cap
        return None

    def _open(self, index: int, allow_dark: bool):
        # Built-in and USB cameras differ in which Windows driver interface they like, so try each.
        backends = [cv2.CAP_DSHOW, cv2.CAP_MSMF] if sys.platform == "win32" else [cv2.CAP_ANY]
        for backend in backends:
            cap = cv2.VideoCapture(index, backend)
            if cap.isOpened():
                cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*"MJPG"))  # full frame rate on USB webcams
                cap.set(cv2.CAP_PROP_FRAME_WIDTH, self.size[0])
                cap.set(cv2.CAP_PROP_FRAME_HEIGHT, self.size[1])
                cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
                for _ in range(15):  # cameras may need a moment
                    ok, frame = cap.read()
                    if ok and frame is not None and (allow_dark or frame.mean() > 3):
                        log.info("Using camera %d (%dx%d)", index, frame.shape[1], frame.shape[0])
                        return cap
                    time.sleep(0.03)
            cap.release()
        return None


class HandSet:
    """Hand landmarks in full-frame coordinates, merged from the full image and zoomed crops."""

    def __init__(self, result=None):
        self.image = [points(h) for h in result.hand_landmarks] if result else []
        self.world = [points(h) for h in result.hand_world_landmarks] if result else []


def brighten(frame: np.ndarray) -> np.ndarray:
    """Lifts dark or backlit pictures; leaves well-lit ones untouched."""
    level = float(np.median(cv2.resize(frame, (64, 36), interpolation=cv2.INTER_AREA).max(axis=2)))
    if level > 95:
        return frame
    gamma = clamp(math.log(130 / 255) / math.log(max(level, 4) / 255), 0.3, 1.0)
    table = (np.linspace(0, 1, 256) ** gamma * 255).astype(np.uint8)
    frame = cv2.LUT(frame, table)
    return cv2.medianBlur(frame, 3) if level < 45 else frame  # dark webcams are noisy


class Vision:
    """Pose and hands, run in parallel, with a zoomed second look at a wrist whose hand was missed."""

    def __init__(self, models: dict[str, bytes], pose: str):
        self.models = models
        self.lite = pose == "lite"
        self.adaptive = pose == "auto"
        self.pose = self._make_pose()
        self.hands = self._make_hands(vision.RunningMode.VIDEO, 2)
        self.zooms = [self._make_hands(vision.RunningMode.IMAGE, 1) for _ in (0, 1)]  # one per wrist, so both can run at once
        self.pool = ThreadPoolExecutor(max_workers=4)
        self.body = None  # last frame's pose
        self.far = 0      # frames in a row in which only the zoomed look found the hands
        self.tick = 0
        self.slow_since = None
        self.started = time.perf_counter()

    def _make_pose(self):
        name = "pose_landmarker_lite.task" if self.lite else "pose_landmarker_full.task"
        return vision.PoseLandmarker.create_from_options(vision.PoseLandmarkerOptions(
            base_options=BaseOptions(model_asset_buffer=self.models[name]), running_mode=vision.RunningMode.VIDEO,
            num_poses=1, min_pose_detection_confidence=0.5, min_tracking_confidence=0.5))

    def _make_hands(self, mode, count: int):
        return vision.HandLandmarker.create_from_options(vision.HandLandmarkerOptions(
            base_options=BaseOptions(model_asset_buffer=self.models["hand_landmarker.task"]), running_mode=mode, num_hands=count,
            min_hand_detection_confidence=0.4, min_hand_presence_confidence=0.4, min_tracking_confidence=0.4))

    def process(self, frame: np.ndarray, stamp: int):
        begin = time.perf_counter()
        rgb = cv2.cvtColor(brighten(frame), cv2.COLOR_BGR2RGB)
        image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
        pose_job = self.pool.submit(self.pose.detect_for_video, image, stamp)
        self.tick += 1
        # A player standing far away is only seen by the zoomed look: skip the full search, except for a check now and then.
        zoom_only = self.far > 5 and self.body is not None and self.tick % 12
        hands = HandSet()
        if zoom_only:
            self._look_closer(rgb, self.body, hands)
        else:
            hands = HandSet(self.hands.detect_for_video(image, stamp))
        pose = pose_job.result()
        self.body = points(pose.pose_landmarks[0]) if pose.pose_landmarks else None
        if self.body is None:
            self.far = 0
        elif not zoom_only:
            direct = len(hands.image)
            self._look_closer(rgb, self.body, hands)
            self.far = self.far + 1 if direct == 0 and hands.image else 0
        elif not hands.image:
            self.far = 0
        self._adapt(begin)
        return pose, hands

    def _look_closer(self, rgb: np.ndarray, body: np.ndarray, hands: HandSet) -> None:
        missing = [s for s in (0, 1) if not self._has_hand(rgb, body, hands, s)]
        for found in self.pool.map(lambda s: self._zoom(rgb, body, s), missing):
            hands.image += found.image
            hands.world += found.world

    @staticmethod
    def _forearm(size: np.ndarray, body: np.ndarray, s: int):
        wrist, elbow = body[WRIST[s], :2] * size, body[ELBOW[s], :2] * size
        return wrist, elbow, max(gap(wrist, elbow), gap(body[SHOULDER[0], :2] * size, body[SHOULDER[1], :2] * size) * 0.5, 30)

    def _has_hand(self, rgb, body, hands: HandSet, s: int) -> bool:
        size = np.array([rgb.shape[1], rgb.shape[0]])
        wrist, _, forearm = self._forearm(size, body, s)
        return any(gap(p[0, :2] * size, wrist) < forearm * 0.6 for p in hands.image)

    def _zoom(self, rgb: np.ndarray, body: np.ndarray, s: int) -> HandSet:
        h, w = rgb.shape[:2]
        size = np.array([w, h])
        wrist, elbow, forearm = self._forearm(size, body, s)
        center = wrist + (wrist - elbow) * 0.3  # the hand lies past the wrist
        half = forearm * 0.8
        x0, y0 = np.maximum(center - half, 0).astype(int)
        x1, y1 = np.minimum(center + half, size).astype(int)
        if x1 - x0 < 24 or y1 - y0 < 24:
            return HandSet()  # the hand is outside the picture
        k = 320 / max(x1 - x0, y1 - y0)
        crop = cv2.resize(rgb[y0:y1, x0:x1], None, fx=k, fy=k, interpolation=cv2.INTER_LINEAR)
        found = HandSet(self.zooms[s].detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(crop))))
        for p in found.image:
            p[:, 0] = (x0 + p[:, 0] * (x1 - x0)) / w
            p[:, 1] = (y0 + p[:, 1] * (y1 - y0)) / h
        return found

    def _adapt(self, begin: float) -> None:
        """Moves to the lighter pose model after 2 seconds of running below about 18 fps."""
        now = time.perf_counter()
        if not self.adaptive or self.lite or now - self.started < 3:
            return
        self.slow_since = (self.slow_since or now) if now - begin > 1 / 18 else None
        if self.slow_since and now - self.slow_since > 2:
            log.info("Switching to the lite pose model to keep the frame rate up.")
            self.pose.close()
            self.lite = True
            self.pose = self._make_pose()

    def close(self) -> None:
        self.pool.shutdown()
        for model in (self.pose, self.hands, *self.zooms):
            model.close()


def text(img, s: str, pos, scale=0.6, color=WHITE) -> None:
    cv2.putText(img, s, pos, cv2.FONT_HERSHEY_DUPLEX, scale, DARK, 4, cv2.LINE_AA)
    cv2.putText(img, s, pos, cv2.FONT_HERSHEY_DUPLEX, scale, color, 1, cv2.LINE_AA)


def draw_tracking(img, t: BowTracker, pose_result, hands: HandSet) -> None:
    """Skeleton, hands, aiming area and fingertip, drawn at the size of the picture it lands on."""
    h, w = img.shape[:2]
    thin = max(1, round(h / 270))

    def px(p):
        return int(p[0] * w), int(p[1] * h)

    if pose_result.pose_landmarks:
        pose = points(pose_result.pose_landmarks[0])
        for a, b in POSE_BONES:
            cv2.line(img, px(pose[a]), px(pose[b]), CYAN, thin + 1, cv2.LINE_AA)
        if t.style == "bow":
            cv2.line(img, px(pose[WRIST[t.front]]), px(pose[ELBOW[1 - t.front]]), ORANGE, thin, cv2.LINE_AA)  # the "bowstring"
    for p in hands.image:
        for a, b in HAND_BONES:
            cv2.line(img, px(p[a]), px(p[b]), GREEN, thin, cv2.LINE_AA)
        for q in p:
            cv2.circle(img, px(q), thin + 1, WHITE, -1, cv2.LINE_AA)
    if not t.out["tracked"] or t.fingertip is None:
        return
    if t.reach is not None:
        center = t.aim_center()
        cv2.rectangle(img, px(center - t.reach), px(center + t.reach), WHITE, 1, cv2.LINE_AA)
    color = ORANGE if t.out["is_pinched"] else CYAN
    cv2.circle(img, px(t.fingertip), thin * 5 + 3, color, thin + 1, cv2.LINE_AA)
    cv2.circle(img, px(t.fingertip), thin + 1, color, -1, cv2.LINE_AA)


def draw_labels(img, t: BowTracker, fps: float) -> None:
    """Text and power meter for the stand-alone preview window."""
    h, w = img.shape[:2]
    o = t.out
    x, top, bottom = w - 50, 70, h - 60
    level = int(bottom - (bottom - top) * o["pull_strength"])
    cv2.rectangle(img, (x - 3, top - 3), (x + 27, bottom + 3), DARK, -1)
    heat = (int(220 * (1 - o["pull_strength"])), int(200 - 90 * o["pull_strength"]), 255)
    cv2.rectangle(img, (x, level), (x + 24, bottom), heat, -1)
    text(img, f"{o['pull_strength'] * 100:.0f}%", (x - 30, bottom + 35), 0.65)
    status, color = ("PINCHED: holding", GREEN) if o["is_pinched"] else ("OPEN", ORANGE)
    if not o["tracked"]:
        status, color = "Show your hands to the camera", RED
    text(img, status, (16, 36), 0.8, color)
    text(img, f"{t.style or '-'}   aim {o['aim_x']:+.2f} {o['aim_y']:+.2f}   pinch {t.pinch_ratio:.2f}   draw {t.draw_ratio:.2f}   front {t.front_mode}   {fps:.0f} fps", (16, 64), 0.5)
    text(img, "C centre   N 0% pull   M 100% pull   F front hand   V camera   Q quit", (16, h - 16), 0.5)


class Link:
    """UDP to and from the game, on this computer only."""

    def __init__(self, port: int, exact: bool):
        self.ports = [port] if exact else list(range(port, port + PORTS))
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sock.bind(("127.0.0.1", 0))
        self.sock.setblocking(False)
        self.game, self.game_seen, self.last_view = None, -99.0, 0.0

    def send(self, message: dict) -> None:
        data = json.dumps(message).encode()
        for port in self.ports:
            self._send(data, port)

    def _send(self, data: bytes, port: int) -> None:
        try:
            self.sock.sendto(data, ("127.0.0.1", port))
        except OSError:
            pass  # the game is closed or busy; the next packet may get through

    def commands(self) -> list[str]:
        found = []
        for _ in range(32):
            try:
                data, (_, port) = self.sock.recvfrom(512)
            except BlockingIOError:
                break
            except OSError:
                continue  # Windows reports "nobody listens on that port" here
            try:
                message = json.loads(data)
            except ValueError:
                continue
            if isinstance(message, dict) and message.get("hello") == 1 and port in self.ports:
                self.game, self.game_seen = port, time.monotonic()
                if message.get("cmd"):
                    found.append(str(message["cmd"]))
        return found

    def wants_view(self) -> bool:
        now = time.monotonic()
        if self.game is None or now - self.game_seen > 3 or now - self.last_view < 0.045:
            return False
        self.last_view = now
        return True

    def send_view(self, img: np.ndarray) -> None:
        ok, jpeg = cv2.imencode(".jpg", img, [cv2.IMWRITE_JPEG_QUALITY, 72])
        if ok and len(jpeg) < 60000:
            self._send(VIEW_MAGIC + jpeg.tobytes(), self.game)


def fit(frame: np.ndarray, size: tuple[int, int]) -> np.ndarray:
    """Small copy for the game's panel, keeping the shape of the picture."""
    k = min(size[0] / frame.shape[1], size[1] / frame.shape[0])
    return cv2.resize(frame, (max(1, round(frame.shape[1] * k)), max(1, round(frame.shape[0] * k))), interpolation=cv2.INTER_AREA)


def parse_args():
    p = argparse.ArgumentParser(description="Webcam bow controller for the Unity slingshot game.")
    p.add_argument("--camera", default="auto", help="auto, a camera number such as 1, or a video file")
    p.add_argument("--model", choices=["auto", "lite", "full"], default="auto", help="pose model; auto starts full and drops to lite when slow")
    p.add_argument("--width", type=int, default=960)
    p.add_argument("--height", type=int, default=540)
    p.add_argument("--port", type=int, default=5055)
    p.add_argument("--game", action="store_true", help="started by the game: no window, exact port, stops with the game")
    p.add_argument("--front", choices=["auto", "left", "right"], default="auto", help="which of your hands aims in bow style")
    p.add_argument("--pull-min", type=float, help="draw ratio that reads as 0%%; learned from your movements by default")
    p.add_argument("--pull-max", type=float, help="draw ratio that reads as 100%%; learned by default")
    args = p.parse_args()
    if (args.pull_min is None) != (args.pull_max is None):
        p.error("use --pull-min and --pull-max together")
    if args.pull_min is not None and args.pull_max - args.pull_min < 0.2:
        p.error("--pull-max must be at least 0.2 above --pull-min")
    return args


def set_up_log(quiet: bool) -> None:
    log.setLevel(logging.INFO)
    handlers = []
    for folder in (HERE, Path(tempfile.gettempdir())):  # the game may be installed where players cannot write
        try:
            handlers.append(logging.handlers.RotatingFileHandler(folder / "tracker.log", maxBytes=200_000, backupCount=1, encoding="utf-8"))
            break
        except OSError:
            pass
    if not quiet:
        handlers.append(logging.StreamHandler())
    for handler in handlers:
        handler.setFormatter(logging.Formatter("%(asctime)s %(message)s", "%H:%M:%S"))
        log.addHandler(handler)


def only_one() -> socket.socket:
    """Holds a port for as long as this tracker runs. A second copy cannot take it."""
    lock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    if sys.platform == "win32":
        lock.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
    for _ in range(20):  # the previous one may still be closing its camera
        try:
            lock.bind(("127.0.0.1", LOCK_PORT))
            return lock
        except OSError:
            time.sleep(0.2)
    sys.exit("The tracker is already running.")


def follow_game() -> None:
    """The game holds our standard input open. When it closes, crashes included, we stop too."""
    try:
        while sys.stdin.buffer.read(64):
            pass
    except (OSError, ValueError, AttributeError):
        pass
    os._exit(0)  # the camera driver is released with the process


def main() -> None:
    args = parse_args()
    set_up_log(args.game)
    if args.game:
        Thread(target=follow_game, daemon=True).start()
    lock = only_one()
    link = Link(args.port, args.game)
    link.send({"tracked": False, "status": "starting"})
    while True:
        try:
            models = ensure_models()
            break
        except RuntimeError as e:
            log.error("%s", e)
            for _ in range(40):  # the mouse works meanwhile; try again every 10 seconds in case the internet returns
                link.send({"tracked": False, "status": "no_model"})
                time.sleep(0.25)

    settings = load_settings()
    camera = Camera(args.camera, (args.width, args.height), settings.get("camera"))
    eyes = Vision(models, args.model)
    tracker = BowTracker(args)
    start = previous = time.perf_counter()
    stamp, fps, seen, faults, dark = -1, 0.0, 0, 0, 0.0
    log.info("Streaming to 127.0.0.1:%d.", args.port)

    try:
        while not camera.finished:
            frame, count = camera.wait(seen)
            for command in link.commands():
                if command == "camera":
                    camera.next()
                elif command == "center":
                    tracker.recenter()
            if count == seen:
                link.send({"tracked": False, "status": camera.status if camera.status != "ok" else "starting"})
                if not args.game:
                    blank = np.zeros((args.height, args.width, 3), np.uint8)
                    text(blank, "No camera found. Plug one in, or allow it in Windows Settings > Privacy > Camera."
                         if camera.status == "no_camera" else "Starting the camera...", (30, args.height // 2), 0.6)
                    cv2.imshow(WINDOW, blank)
                    if cv2.waitKey(1) & 0xFF in (ord("q"), 27):
                        break
                continue
            seen = count
            if args.camera == "auto" and settings.get("camera") != camera.index:
                settings["camera"] = camera.index
                try:
                    SETTINGS.write_text(json.dumps(settings), encoding="utf-8")
                except OSError:
                    pass

            # Mirror the image so that moving your hand to your right aims right.
            frame = cv2.flip(frame, 1)
            now = time.perf_counter()
            dt = clamp(now - previous, 1e-3, 0.2)
            previous = now
            fps += 0.1 * (1 / dt - fps)
            stamp = max(stamp + 1, int((now - start) * 1000))  # VIDEO mode needs increasing timestamps
            dark += 0.1 * (float(frame[::16, ::16].mean() < 6) - dark)

            try:
                pose, hands = eyes.process(frame, stamp)
                out = tracker.update(pose, hands, frame.shape[1] / frame.shape[0], now, dt)
                faults = 0
            except Exception:
                faults += 1
                log.exception("Tracking error %d", faults)
                if faults > 30:
                    raise
                if faults % 10 == 0:  # start the models afresh
                    eyes.close()
                    eyes = Vision(models, args.model)
                link.send({"tracked": False, "status": "starting"})
                continue
            link.send({**out, "status": "dark" if dark > 0.7 else "ok", "fps": round(fps)})

            if link.wants_view():
                view = fit(frame, VIEW_SIZE)
                draw_tracking(view, tracker, pose, hands)
                link.send_view(view)
            if args.game:
                continue
            draw_tracking(frame, tracker, pose, hands)
            draw_labels(frame, tracker, fps)
            cv2.imshow(WINDOW, frame)
            key = cv2.waitKey(1) & 0xFF
            if key in (ord("q"), 27) or cv2.getWindowProperty(WINDOW, cv2.WND_PROP_VISIBLE) < 1:
                break
            if key == ord("v"):
                camera.next()
            elif key == ord("c"):
                tracker.recenter()
            elif key == ord("n"):
                tracker.calibrate_pull(0)
            elif key == ord("m"):
                tracker.calibrate_pull(1)
            elif key == ord("f"):
                modes = ["auto", "left", "right"]
                tracker.front_mode = modes[(modes.index(tracker.front_mode) + 1) % 3]
    finally:
        camera.stop()
        eyes.close()
        lock.close()
        cv2.destroyAllWindows()


if __name__ == "__main__":
    code = 0
    try:
        main()
    except SystemExit as e:
        code = e.code if isinstance(e.code, int) else 1
        if e.code and code == 1:
            print(e.code, file=sys.stderr)
    except Exception:
        log.exception("The tracker stopped")
        code = 1
    logging.shutdown()
    os._exit(code)  # a normal exit would wait for, and trip over, the thread that listens to the game
