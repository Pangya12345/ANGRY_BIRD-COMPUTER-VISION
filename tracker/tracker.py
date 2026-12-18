"""FURIOUS FUEL webcam tracker: turns your bare hands into the slingshot.

The game starts this by itself. To run it alone (Windows), double-click start_tracker.bat, or:
    python -m venv .venv
    .venv\\Scripts\\python -m pip install -r requirements.txt
    .venv\\Scripts\\python tracker.py

Works with a laptop's built-in camera or a desktop USB webcam. The first camera that delivers a picture is used,
an unplugged camera is picked up again when it returns, and slow computers move to a lighter body model.

How to play:
    aim    point with the tip of the index finger
    grab   pinch, or close the hand
    power  pull the elbow and the arm back, away from the screen
    fire   open the hand
With two hands ("hands") one points while the other pulls; with one hand ("solo") the aim stays where it was at the grab.
The line of movement in the picture is red until you are in the right position to shoot, then green.
The browser version follows the same rules: Assets/WebGLTemplates/FuriousFuel/hands/hands.js.

Everything stays on this computer. UDP on 127.0.0.1 only:
    tracker -> game  {"aim_x": -1..1, "aim_y": -1..1, "pull_strength": 0..1, "is_pinched": bool, "tracked": bool,
                      "status": "ok" | "starting" | "no_camera" | "dark", "style": "hands" | "solo", "ready": bool, "hint": text, "fps": n}
    game -> tracker  {"hello": 1, "cmd": "" | "camera" | "center"}
    tracker -> game  b"FFCAM1" + JPEG, only to a game that said hello in the last 3 seconds

Keys in the preview window:
    V  switch to the next camera            C  centre the aim on where your pointing finger is now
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
SHOULDER, ELBOW, WRIST = (11, 12), (13, 14), (15, 16)
HAND_BONES = [(0, 1), (1, 2), (2, 3), (3, 4), (0, 5), (5, 6), (6, 7), (7, 8), (5, 9), (9, 10), (10, 11), (11, 12),
              (9, 13), (13, 14), (14, 15), (15, 16), (13, 17), (17, 18), (18, 19), (19, 20), (0, 17)]
THUMB_TIP, INDEX_TIP, MIDDLE_TIP, INDEX_KNUCKLE, MIDDLE_KNUCKLE, PINKY_KNUCKLE = 4, 8, 12, 5, 9, 17

GRIP_CLOSE, GRIP_OPEN = 0.38, 0.58    # how open the hand is, see grip(); with hysteresis
GRIP_WIDE = 0.85                      # wide open needs no second look
LOST_GRACE, HELD_GRACE = 0.4, 0.9     # seconds a hand may be missing; longer in the middle of a draw
READY_PULL = 0.62                     # the gold mark on the game's power gauge: from here on the bird reaches the target
FULL_DRAW = 0.45                      # metres the hand moves away from the screen for full power
AHEAD = 0.045                         # seconds the aim runs ahead, to make up for the time a picture takes
TRAIL = 0.9                           # seconds the line of movement stays visible

PORTS = 4                             # the game listens on the first free port from --port upward
LOCK_PORT = 5070                      # held while running, so two trackers never fight over the camera
STYLE_DELAY = 0.5                     # seconds another way of playing must be visible before switching to it
VIEW_SIZE = (448, 252)                # picture sent to the game's camera panel
VIEW_MAGIC = b"FFCAM1"

GREEN, RED, WHITE, DARK = (107, 242, 53), (59, 59, 255), (255, 255, 255), (45, 25, 35)


class OneEuro:
    """One Euro filter: heavy smoothing when still, little lag when moving (Casiez et al., 2012)."""

    def __init__(self, min_cutoff: float, beta: float, d_cutoff: float = 2.0):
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


class Grip:
    """Open or closed hand, with hysteresis. A change must last two pictures, which rejects single-picture glitches."""

    def __init__(self):
        self.closed = False
        self._pending = 0

    def update(self, ratio: float) -> bool:
        change = ratio > GRIP_OPEN if self.closed else ratio < GRIP_CLOSE
        self._pending = self._pending + 1 if change else 0
        if self._pending >= 2 or change and self.closed and ratio > GRIP_WIDE:
            self.closed = not self.closed
            self._pending = 0
        return self.closed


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


def closeness(hand: np.ndarray, world: np.ndarray, scale: np.ndarray) -> float:
    """How large the hand appears for its real size: falls as it moves away from the camera, however it is turned."""
    a, b = np.array(HAND_BONES).T
    seen = np.linalg.norm((hand[a, :2] - hand[b, :2]) * scale, axis=1).sum()
    real = np.linalg.norm(world[a, :2] - world[b, :2], axis=1).sum()
    return max(float(seen / max(real, 1e-4)), 1e-4)


def distance(near: float) -> float:
    """Metres from the camera, for the usual webcam lens."""
    return 0.9 / near


def stretch(world: np.ndarray, tip: int, knuckle: int) -> float:
    return gap(world[0], world[tip]) / max(gap(world[0], world[knuckle]), 1e-4)


def grip(world: np.ndarray) -> float:
    """How open the hand is: the smaller of the pinch gap and the stretch of the index and middle fingers. A pointing hand
    rests its thumb on the curled middle finger, which is neither a pinch nor a fist."""
    palm = max(gap(world[0], world[MIDDLE_KNUCKLE]), 1e-4)
    index, middle = stretch(world, INDEX_TIP, INDEX_KNUCKLE), stretch(world, MIDDLE_TIP, MIDDLE_KNUCKLE)
    pinch = gap(world[THUMB_TIP], world[INDEX_TIP])
    if index > 1.5:
        return pinch / palm
    return min(min(pinch, gap(world[THUMB_TIP], world[MIDDLE_TIP])) / palm, 0.2 + max(0.0, (index + middle) / 2 - 1.05) * 1.15)


class Body:
    """The pose model's answer for one picture."""

    def __init__(self, result):
        self.image = points(result.pose_landmarks[0])
        self.world = points(result.pose_world_landmarks[0])
        self.seen = [p.visibility for p in result.pose_landmarks[0]]


class Anchor:
    """What the grab looked like: power, and the aim of one-handed play, are measured from there."""

    def __init__(self, near: float, apart: float = 0.0, at=None, aim=None, palm: float = 0.1):
        self.near, self.apart, self.at, self.aim, self.palm = near, apart, at, aim, palm
        self.arm = self.elbow = None
        self.power = self.lead = self.peak = 0.0


class Sling:
    """Turns the player's bare hands into the slingshot. Same rules as hands.js in the browser version."""

    def __init__(self):
        self.style = None     # "hands" or "solo"
        self._wanted, self._wanted_since = None, 0.0
        self.centers = {}     # per style: the fingertip position that means "aim at the middle of the fort"
        self.reach = None     # how far the fingertip travels from the centre to the edge of the aiming area
        self.fingertip = None
        self.last_seen = -99.0
        self.steady_since = None
        self.full = 1.0       # how much of the expected elbow travel this player uses for a full draw; learned
        self.aim_filters = OneEuro(1.5, 3.5), OneEuro(1.5, 3.5)
        self.pull_filter = OneEuro(2.0, 2.5)
        self.trails = {"tip": deque(), "pull": deque()}  # the line of movement: (time, x, y)
        self.out = dict(aim_x=0.0, aim_y=0.0, pull_strength=0.0, is_pinched=False, tracked=False, style="", ready=False, hint="")
        self._forget()

    def _forget(self) -> None:
        self.grip = Grip()
        self.anchor = None
        self.last_hands = None         # (pointing wrist, pulling wrist) in the previous picture
        self.recent = deque(maxlen=40)  # recent (time, aim), to undo the jerk of grabbing
        self.arm = None                # shoulder, elbow and wrist of the pulling arm in the picture
        self.puller = None             # where the pulling hand is in the picture
        self.near = 1.0
        for f in (*self.aim_filters, self.pull_filter):
            f.reset()

    def update(self, found: HandSet, body: Body | None, aspect: float, now: float, dt: float) -> dict:
        scale = np.array([aspect, 1.0])
        count = len(found.image)
        self._choose_style(None if count == 0 else "solo" if count == 1 else "hands", now)
        self.arm = None
        was = self.grip.closed
        if self.style == "hands":
            seen = self._two_hands(found, body, scale, dt)
        else:
            seen = self.style == "solo" and self._one_hand(found, body, scale, now, dt)
        if was and not self.grip.closed:
            self._learn()
        if not self.grip.closed:
            self.anchor = None
        if seen:
            self.last_seen = now
            if self.steady_since is None:
                self.steady_since = now
            if self.style not in self.centers and now - self.steady_since > 1.0:
                self.recenter()
        else:
            self.steady_since = None
        tracked = now - self.last_seen < (HELD_GRACE if self.grip.closed else LOST_GRACE)
        if not tracked:
            self._forget()  # the game treats this as "cancel", so losing a hand never fires the bird
        self.out.update(is_pinched=self.grip.closed, tracked=tracked, style=self.style or "")
        self._judge(found)
        self._mark(now)
        return self.out

    def _judge(self, found: HandSet) -> None:
        """Is this the right position to shoot? Says so, or names the next step."""
        o = self.out
        o["ready"] = o["tracked"] and o["is_pinched"] and o["pull_strength"] >= READY_PULL - (0.03 if o["ready"] else 0)  # no flicker at the edge
        if not o["tracked"]:
            o["hint"] = ""
        elif o["is_pinched"]:
            o["hint"] = "READY! OPEN YOUR HAND" if o["ready"] else "PULL YOUR ELBOW BACK"
        elif not any(stretch(w, INDEX_TIP, INDEX_KNUCKLE) > 1.45 for w in found.world):
            o["hint"] = "POINT WITH ONE FINGER"
        elif self.fingertip is None or self.reach is None or np.any(np.abs(self.fingertip - self.aim_center()) > self.reach * 1.3):
            o["hint"] = "POINT INSIDE THE FRAME"
        else:
            o["hint"] = "GRAB WITH THE OTHER HAND" if self.style == "hands" else "CLOSE YOUR HAND TO GRAB"

    def _mark(self, now: float) -> None:
        o = self.out
        if o["tracked"] and self.fingertip is not None and not (self.style == "solo" and o["is_pinched"]):
            self.trails["tip"].append((now, *self.fingertip))
        at = self.arm[1] if self.arm is not None else self.puller
        if o["tracked"] and o["is_pinched"] and at is not None:
            self.trails["pull"].append((now, *at))
        for trail in self.trails.values():
            while trail and now - trail[0][0] > TRAIL:
                trail.popleft()

    def _choose_style(self, wanted, now: float) -> None:
        if wanted is None or self.grip.closed:  # never change in the middle of a draw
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
        return np.clip(self.centers.get(self.style, np.array([0.5, 0.47])), self.reach + 0.03, 0.97 - self.reach)

    def _set_aim(self, fingertip: np.ndarray, palm: float, scale: np.ndarray, dt: float) -> None:
        height = clamp(palm * 1.5, 0.14, 0.28)
        reach = np.array([height / scale[0] * 1.25, height])
        self.fingertip = fingertip.copy()
        self.reach = reach if self.reach is None else self.reach + 0.05 * (reach - self.reach)
        raw = (fingertip - self.aim_center()) / self.reach
        self.out["aim_x"] = self._follow(self.aim_filters[0], float(raw[0]), dt)
        self.out["aim_y"] = self._follow(self.aim_filters[1], float(-raw[1]), dt)

    @staticmethod
    def _follow(f: OneEuro, value: float, dt: float) -> float:
        x, speed = f(value, dt), abs(f.dx)
        return clamp(x + (f.dx * AHEAD * min(1.0, speed - 0.5) if speed > 0.5 else 0.0), -1, 1)

    # -- power

    def _read_arm(self, wrist: np.ndarray, palm: float, body: Body | None, scale: np.ndarray):
        """What the elbow shows: (side, how far it is behind the shoulder in upper arms, how sharply it is bent in degrees)."""
        if body is None:
            return None
        if self.anchor is not None and self.anchor.arm is not None:
            side = self.anchor.arm[0]  # never swap arms in the middle of a draw
        else:
            far = [gap(body.image[WRIST[k], :2] * scale, wrist) for k in (0, 1)]
            side = int(far[1] < far[0])
            if far[side] >= max(palm * 1.6, 0.16):
                return None
        s, e, w = SHOULDER[side], ELBOW[side], WRIST[side]
        at = body.image[e]
        if body.seen[s] < 0.5 or body.seen[e] < 0.5 or not -0.02 < at[0] < 1.02 or at[1] > 1.02:
            return None
        S, E, W = body.world[s], body.world[e], body.world[w]
        upper, fore = max(gap(S, E), 0.05), max(gap(E, W), 0.05)
        bend = math.degrees(math.acos(clamp(float(np.dot(S - E, W - E)) / (upper * fore), -1, 1)))
        self.arm = body.image[[s, e, w], :2].copy()
        return side, float(E[2] - S[2]) / upper, bend

    def _draw(self, arm, near: float, other: float, dt: float) -> None:
        """Power since the grab, 0 to 1 and a little beyond: the elbow going back and the hand leaving the screen add up.
        "other" counts while no elbow is in the picture: hands moving apart, or the hand moving down."""
        a = self.anchor
        away = max(0.0, (distance(near) - distance(a.near)) / FULL_DRAW)
        if arm and a.arm is None:  # also when it comes into view later: go on from here
            a.arm, a.lead, a.elbow = arm, a.power, self.arm[1].copy()
        if arm:
            # Whoever starts with a bent elbow has less way to go.
            back = (arm[1] - a.arm[1]) / clamp(0.75 - a.arm[1], 0.6, 1.5)
            bend = (a.arm[2] - arm[2]) / clamp(a.arm[2] - 40, 45, 110)
            elbow = max(back, bend, 0.0)
            a.power = a.lead + (max(elbow, away) + 0.2 * min(elbow, away)) / self.full
        elif a.arm is None:
            a.power = max(away, other)
        a.peak = max(a.peak, a.power)
        self.out["pull_strength"] = clamp(self.pull_filter(clamp((a.power - 0.05) / 0.95, -0.1, 1.2), dt), 0, 1)

    def _learn(self) -> None:
        """Fits 100% to this player: near their usual full draw, within reason."""
        a = self.anchor
        if a is not None and a.arm is not None and a.lead <= 0.1 and a.peak >= 0.45:
            self.full = clamp(self.full + 0.3 * (self.full * a.peak * 0.95 - self.full), 0.6, 1.15)

    # -- the two ways to play

    def _two_hands(self, found: HandSet, body: Body | None, scale: np.ndarray, dt: float) -> bool:
        """One hand points, the other grabs and pulls."""
        hands = found.image[:2]
        wrists = [h[0, :2] * scale for h in hands]
        opened = [grip(w) for w in found.world[:2]]
        front = back = None
        if len(hands) > 1:
            front = 0 if opened[0] >= opened[1] else 1
            if self.last_hands is not None:  # follow each hand from picture to picture
                straight = gap(wrists[0], self.last_hands[0]) + gap(wrists[1], self.last_hands[1])
                crossed = gap(wrists[1], self.last_hands[0]) + gap(wrists[0], self.last_hands[1])
                front = 0 if straight <= crossed else 1
                if not self.grip.closed and opened[front] < GRIP_CLOSE and opened[1 - front] > GRIP_OPEN:
                    front = 1 - front  # the other hand is the one that grabs
            back = 1 - front
        elif len(hands) == 1 and self.grip.closed and self.last_hands is not None:  # one hand is hidden for a moment: go on with the other
            if gap(wrists[0], self.last_hands[0]) <= gap(wrists[0], self.last_hands[1]):
                front = 0
            else:
                back = 0
        else:
            return False

        self.last_hands = (self.last_hands[0] if front is None else wrists[front], self.last_hands[1] if back is None else wrists[back])
        palm = sum(palm_size(h, scale) for h in hands) / len(hands)
        if front is not None:
            self._set_aim(hands[front][INDEX_TIP, :2], palm, scale, dt)
        before = self.grip.closed
        if back is not None:
            self.grip.update(opened[back])
            self.puller = hands[back][MIDDLE_KNUCKLE, :2].copy()
            self.near = closeness(hands[back], found.world[back], scale)
        arm = self._read_arm(self.last_hands[1], palm, body, scale)
        apart = gap(*self.last_hands) / palm
        if self.grip.closed:
            if not before or self.anchor is None:
                self.anchor = Anchor(self.near, apart=min(apart, 3.0))
                self.pull_filter.reset()
            self._draw(arm, self.near, (apart - self.anchor.apart) / 5.0, dt)
        elif not before:
            self.out["pull_strength"] = 0.0  # the packet that fires still carries the power
        return front is not None and back is not None or self.grip.closed and self.arm is not None

    def _one_hand(self, found: HandSet, body: Body | None, scale: np.ndarray, now: float, dt: float) -> bool:
        """Point to aim, close the hand, pull back, open to fire."""
        if not found.image:
            return False
        i = 0
        if self.last_hands is not None and len(found.image) > 1:
            i = min(range(len(found.image)), key=lambda k: gap(found.image[k][0, :2] * scale, self.last_hands[0]))
        hand, world = found.image[i], found.world[i]
        knuckle, wrist = hand[MIDDLE_KNUCKLE, :2].copy(), hand[0, :2] * scale
        self.last_hands = wrist, wrist
        self.puller = knuckle
        palm, near, before = palm_size(hand, scale), closeness(hand, world, scale), self.grip.closed
        arm = self._read_arm(wrist, palm, body, scale)
        if self.grip.update(grip(world)):
            if not before or self.anchor is None:
                # Closing the fingers drags the fingertip down, so take the aim from just before.
                steady = [a for t, a in self.recent if t <= now - 0.18]
                self.anchor = Anchor(near, at=knuckle, aim=steady[-1] if steady else (self.out["aim_x"], self.out["aim_y"]), palm=palm)
                self.pull_filter.reset()
            a = self.anchor
            self.fingertip = hand[INDEX_TIP, :2].copy()
            self.out["aim_x"] = clamp(self.aim_filters[0](a.aim[0] - float(knuckle[0] - a.at[0]) * scale[0] / a.palm * 0.25, dt), -1, 1)  # like a real sling
            self.out["aim_y"] = clamp(self.aim_filters[1](a.aim[1], dt), -1, 1)
            self._draw(arm, near, float(knuckle[1] - a.at[1]) / a.palm / 2, dt)
            return True
        if before:
            return True  # the packet that fires keeps the aim and the power of the draw
        self._set_aim(hand[INDEX_TIP, :2], palm, scale, dt)
        self.recent.append((now, (self.out["aim_x"], self.out["aim_y"])))
        self.out["pull_strength"] = 0.0
        return True

    def recenter(self) -> None:
        if self.fingertip is not None and self.style:
            self.centers[self.style] = self.fingertip.copy()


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


def draw_tracking(img, t: Sling, hands: HandSet, now: float) -> None:
    """Hands, pulling arm, aiming area and the line of movement: red until the player is in the right position to shoot, then green."""
    h, w = img.shape[:2]
    thin = max(1, round(h / 270))
    color = GREEN if t.out["ready"] else RED

    def px(p):
        return int(p[0] * w), int(p[1] * h)

    for p in hands.image:
        for a, b in HAND_BONES:
            cv2.line(img, px(p[a]), px(p[b]), WHITE, thin, cv2.LINE_AA)
    glow = img.copy()
    for trail in t.trails.values():
        line = list(trail)
        for a, b in zip(line, line[1:]):
            if b[0] - a[0] > 0.25 or math.hypot(b[1] - a[1], b[2] - a[2]) > 0.3:
                continue  # another hand, or it was lost in between
            young = clamp(1 - (now - b[0]) / TRAIL, 0, 1)
            cv2.line(glow, px(a[1:]), px(b[1:]), color, 1 + round(11 * thin * young), cv2.LINE_AA)
            cv2.line(img, px(a[1:]), px(b[1:]), color, 1 + round(3 * thin * young), cv2.LINE_AA)
    if t.arm is not None and t.out["tracked"]:
        for a, b in ((0, 1), (1, 2)):
            cv2.line(glow, px(t.arm[a]), px(t.arm[b]), color, 11 * thin, cv2.LINE_AA)
            cv2.line(img, px(t.arm[a]), px(t.arm[b]), color, 3 * thin, cv2.LINE_AA)
    cv2.addWeighted(glow, 0.3, img, 0.7, 0, dst=img)
    if not t.out["tracked"] or t.reach is None:
        return

    if t.out["is_pinched"]:
        if t.arm is not None and t.anchor is not None and t.anchor.elbow is not None:  # where the elbow was at the grab
            cv2.line(img, px(t.anchor.elbow), px(t.arm[1]), WHITE, thin + 1, cv2.LINE_AA)
            cv2.circle(img, px(t.anchor.elbow), 5 * thin, WHITE, thin, cv2.LINE_AA)
        at = t.arm[1] if t.arm is not None else t.puller
        if at is not None:  # the power, as a ring that closes
            cv2.circle(img, px(at), 16 * thin, DARK, 6 * thin, cv2.LINE_AA)
            cv2.ellipse(img, px(at), (16 * thin, 16 * thin), -90, 0, max(3, int(360 * t.out["pull_strength"])), color, 4 * thin, cv2.LINE_AA)
    if t.fingertip is None or t.style == "solo" and t.out["is_pinched"]:
        return
    center, n = t.aim_center(), 13 * thin
    for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        x, y = px(center + t.reach * (sx, sy))
        cv2.line(img, (x, y), (x - sx * n, y), color, thin + 1, cv2.LINE_AA)
        cv2.line(img, (x, y), (x, y - sy * n), color, thin + 1, cv2.LINE_AA)
    if t.out["is_pinched"] and t.puller is not None:
        cv2.line(img, px(t.fingertip), px(t.puller), color, 2 * thin, cv2.LINE_AA)  # the rubber band
    cv2.circle(img, px(t.fingertip), 8 * thin, color, 2 * thin, cv2.LINE_AA)
    cv2.circle(img, px(t.fingertip), 2 * thin, WHITE, -1, cv2.LINE_AA)


def draw_labels(img, t: Sling, fps: float) -> None:
    """Text and power meter for the stand-alone preview window."""
    h, w = img.shape[:2]
    o = t.out
    x, top, bottom = w - 50, 70, h - 60
    level = int(bottom - (bottom - top) * o["pull_strength"])
    color = GREEN if o["ready"] else RED
    cv2.rectangle(img, (x - 3, top - 3), (x + 27, bottom + 3), DARK, -1)
    cv2.rectangle(img, (x, level), (x + 24, bottom), color, -1)
    text(img, f"{o['pull_strength'] * 100:.0f}%", (x - 30, bottom + 35), 0.65)
    text(img, o["hint"], (16, 36), 0.8, color)
    text(img, f"{t.style or '-'}   aim {o['aim_x']:+.2f} {o['aim_y']:+.2f}   {fps:.0f} fps", (16, 64), 0.5)
    text(img, "C centre   V camera   Q quit", (16, h - 16), 0.5)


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
        if self.game is None or now - self.game_seen > 3 or now - self.last_view < 0.03:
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
    p = argparse.ArgumentParser(description="Webcam hand controller for the Unity slingshot game.")
    p.add_argument("--camera", default="auto", help="auto, a camera number such as 1, or a video file")
    p.add_argument("--model", choices=["auto", "lite", "full"], default="auto", help="pose model; auto starts full and drops to lite when slow")
    p.add_argument("--width", type=int, default=960)
    p.add_argument("--height", type=int, default=540)
    p.add_argument("--port", type=int, default=5055)
    p.add_argument("--game", action="store_true", help="started by the game: no window, exact port, stops with the game")
    return p.parse_args()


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
    tracker = Sling()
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
                out = tracker.update(hands, Body(pose) if pose.pose_landmarks else None, frame.shape[1] / frame.shape[0], now, dt)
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
                draw_tracking(view, tracker, hands, now)
                link.send_view(view)
            if args.game:
                continue
            draw_tracking(frame, tracker, hands, now)
            draw_labels(frame, tracker, fps)
            cv2.imshow(WINDOW, frame)
            key = cv2.waitKey(1) & 0xFF
            if key in (ord("q"), 27) or cv2.getWindowProperty(WINDOW, cv2.WND_PROP_VISIBLE) < 1:
                break
            if key == ord("v"):
                camera.next()
            elif key == ord("c"):
                tracker.recenter()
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
