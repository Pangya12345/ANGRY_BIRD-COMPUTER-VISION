# FURIOUS FUEL

A 3D slingshot game you play with your bare hands in front of a webcam, or with the mouse.

**Play it in your browser: https://pangya12345.github.io/ANGRY_BIRD-COMPUTER-VISION/**

Nothing to install. Press **ON** in the camera window to play with your hands: the picture is only looked at inside your own browser and is never sent anywhere.

| | |
|---|---|
| Aim | Point with the tip of your finger |
| Pull | Close your hand and pull your elbow back: the further, the harder the shot. The line in the camera picture turns from red to green when you are ready (mouse: hold and drag down) |
| Shoot | Open your hand (mouse: let go) |
| Use a bird's power | Close your hand, click or press Space while it flies |

Four levels, each harder than the one before, and five birds: Robin, Gale (whirlwind), Fuse (bomb), Trio (splits into three) and Rocky (boulder).

## For developers

- Unity 6000.6.7f1, Universal Render Pipeline. Open the folder in Unity and play `Assets/AnimeSlingshot/AnimeSlingshot.unity`.
- The scene is generated: menu **Tools > Anime Slingshot > Rebuild Scene**.
- Desktop hand tracking: [tracker/tracker.py](tracker/tracker.py). Browser hand tracking: [hands.js](Assets/WebGLTemplates/FuriousFuel/hands/hands.js).
- Web version: GitHub rebuilds it after every push once the Unity licence is stored in the repository's secrets, see [web.yml](.github/workflows/web.yml). [publish_web.bat](publish_web.bat) does the same from your own computer.

Fonts: Lilita One and Nunito (SIL Open Font License). Hand tracking: MediaPipe (Apache License 2.0).
