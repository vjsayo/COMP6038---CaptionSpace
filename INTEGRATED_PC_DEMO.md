# Integrated PC demo

Open `Assets/CaptionSpace/Scenes/CaptionSpace_Main.unity` and press Play.
Choose **Start Conversation**, enter a speaker name, then **Confirm speaker**.
Speak in English into the PC microphone. Partial and final Vosk results appear in the caption panel beside the entered name.

**Hide Captions** and **Show Captions** change the panel visibility without stopping recognition. **Reset Position** restores the caption position. **Back to Menu** stops recognition; a new conversation can then use a different name.

Drag the caption panel to move it. Use its **-** and **+** buttons to change the size, or drag the **//** corner diagonally. Size changes scale the text too, with limits to keep the controls usable. **Reset Position** now restores both size and position.

This connects the existing Task 2 offline recognizer to the main interface. The original microphone and speech test scenes are still available. It supports one manually named speaker at a time, without automatic speaker identification.

For this PC demonstration, desktop XR startup and automatic simulator creation are disabled. The main scene is the enabled build scene, and Play uses a normal scene/domain reload.

Tested on Windows with the packaged Vosk WAV and a live microphone on 6 December 2026. Recognition can make mistakes. No Quest/headset test has been performed.

To repeat the automated integration test, use **CaptionSpace > Task 2 > Run integrated PC smoke test**. It checks the caption events, name, controls, stopping and restarting with a second name. Its report is written to `Temp/IntegratedDemoSmokeTest.json`. To reapply the scene configuration, stop Play and use **CaptionSpace > Task 2 > Configure integrated PC demonstration**.

## Quest interaction scene — hardware test pending

`Assets/CaptionSpace/Scenes/CaptionSpace_Quest.unity` is a separate world-space version with Unity's XRI 3.6.1 Starter Assets rig, controller UI rays, XR UI Input Module and Tracked Device Graphic Raycaster. Android OpenXR, Meta Quest support and the Touch Plus controller profile are enabled. The PC scene remains the enabled build scene; choose the Quest scene instead for a headset build and complete Android/OpenXR build validation before deployment.

The intended controller interaction is to point at the panel, hold the UI press trigger, move the ray and release. The **+**, **-** and corner resize handle use the same pointer system. Simulated tracked-ray events are covered by the integration test, including a rotated world-space canvas. This does not establish that the application works on a physical Quest.

The board stays at a fixed world-space depth of two metres. Caption positioning is manual within that board. There is no passthrough, automatic person detection or person-following anchor. Seeing a real speaker with captions beside them requires further mixed-reality/passthrough work and a headset test.
