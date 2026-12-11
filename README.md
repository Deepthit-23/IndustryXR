# IndustryXR — TwinSight Bulankotron VR Sheet-Straightener Simulation

**Repository:** <https://github.com/Sam008055/IndustryXR.git>

An interactive **Unity XR (Meta Quest / OpenXR + Desktop)** industrial digital-twin training simulation for the **Bulankotron sheet-straightener** machine. Operators and trainees can inspect 360+ machine components, operate physical interlocks and controls, diagnose and repair fault scenarios under safety lockouts, and query an AI voice/text assistant grounded in live machine telemetry.

---

## Key Features

- **Physical Operating Interlocks & State Machine (`MachineSimulation`)**
  - Deterministic states: `POWER ISOLATED`, `POWER OFF · COASTING`, `READY`, `DRIVE STARTING`, `STRAIGHTENING`, `STOPPING`, `MATERIAL FEED STOPPED`, and `DRIVE SPEED ABNORMAL`.
  - Power isolation lever and sheet-loading grip handwheel interlocks are enforced before starting the drive.
  - Synchronized motion across motor shaft, fan, small/large pulleys (derived pulley ratio), coil, 3 straightening rollers, 6 roller gears, cycling finishing heads, advancing sheet stock, and stacked output sheets.
  - Procedural 3D motor audio scaled to simulated RPM.
  - Material profiles (`MildSteel`, `Aluminium`, `StainlessSteel`) defining recommended grip and RPM ranges.

- **Safety-Gated Fault Injection & Physical Repair (`MachineFaultController`)**
  - **Fault 1 — Control Cable Disconnection:** Start command produces no drive response; reconnect the replacement control cable into the cabinet socket.
  - **Fault 2 — Sheet Jam:** Delayed material feed jam with a skewed sheet at the roller guide; drag the jammed sheet into the green alignment guide to clear.
  - **Fault 3 — Belt Slip:** Drive belt wobbles off its seated pose and Disc 2 tilts; reseat the drive belt over the motor and driven pulley grooves.
  - **Safety Lockout Enforcement:** Repairs require stopping the drive, waiting for `0 RPM`, and isolating main cabinet power (`SafeForHands`) before manipulating repair parts. Guided translucent snap zones transition from amber to green when aligned.

- **Meta Quest Hand Tracking, Controllers & Desktop Mode**
  - Built on **Unity `6000.6.8f1`**, **OpenXR (`1.18.0`)**, **XR Interaction Toolkit (`3.6.1`)**, **XR Hands (`1.9.0`)**, and **Meta XR SDK Core (`205.0.0`)**.
  - Headset-independent hand-input bridges (`HandInteractionBridge`, `QuestHandInteractionDriver`) supporting thumb+index pinch interactions, controller thumbsticks, and desktop mouse/keyboard inspection.

- **Agnes AI Maintenance Trainer (`AgnesAssistantController`, `server/agnes-proxy`)**
  - Answers voice and text questions with `agnes-2.5-flash`, grounded in a live machine-state snapshot (`MachineStateRegistry`).
  - Uses Agnes tool calling to highlight the component it is talking about on the 3D machine.
  - Coaches the trainee after each scored fault exercise. The score comes from fixed rules, not from the AI.
  - Calls Agnes through a Cloudflare Worker, so the API key is never stored in Unity or the APK. Setup: [server/agnes-proxy/README.md](server/agnes-proxy/README.md).
  - Speech-to-text uses a separate Groq-based service, because Agnes does not list a speech model. The same service is a labelled backup until the Agnes proxy URL is set.
  - Includes a world-space / desktop assistant UI with text input (`ASK`) and text-to-speech (`QuestTextToSpeech`).

---

## Controls

### Meta Quest (VR / OpenXR)
- **Left Thumbstick:** Move
- **Right Thumbstick:** Turn
- **Thumb + Index Pinch (beside a part):** Grab / operate control or repair object; separate fingers to release
- **Hold Left Thumb + Middle Fingertip (`0.6s`):** Toggle voice recording to transcribe and ask the AI assistant
- **Left Controller `X` Button:** Alternate voice recording toggle

### Desktop / Unity Editor
- **Click cabinet door:** Open / close electrical cabinet
- **Click yellow cabinet lever:** Switch main power ON / OFF
- **Drag yellow handwheel (while stopped):** Tighten sheet-loading coil grip
- **Press red `START / STOP` button:** Start or stop the machine
- **Drag `LINE SPEED / RPM` knob:** Adjust requested motor RPM (`20–90 RPM`)
- **Instructor panel (`FAULT 1`, `FAULT 2`, `FAULT 3`):** Trigger fault scenarios
- **Click any machine component:** Highlight and inspect component status
- **Right-click + drag / Mouse wheel / `F`:** Orbit camera / Zoom / Reset camera
- **`V` key or Desktop Assistant Input:** Test microphone voice input or submit a text question

---

## Project Setup & Building for Meta Quest

1. Clone the repository:
   ```bash
   git clone https://github.com/Sam008055/IndustryXR.git
   ```
2. Open the project in **Unity `6000.6.8f1`** (or compatible Unity 6 release) and allow packages to resolve and scripts to compile.
3. Switch the Build Profile / Platform to **Android**.
4. In the Unity menu, run **`TwinSight > Configure Quest OpenXR`**.
5. Open **`Project Settings > XR Plug-in Management > Project Validation`**, select the **Android** tab, and apply **Fix All** where applicable.
6. Under **Android OpenXR Features**, verify **Hand Tracking**, **Meta Hand Tracking Aim**, **Oculus Touch Controller Profile**, and **Meta Quest Support** are enabled.
7. Open **`Assets/TwinSight/Scenes/BulankotronLab.unity`** (or regenerate via **`TwinSight > Build Sheet Straightener Lab`**) and build the **ARM64 APK**.

> See [QUEST_SETUP.md](QUEST_SETUP.md) and [Assets/TwinSight/README.md](Assets/TwinSight/README.md) for additional setup and engineering notes.

---

## Repository Structure

```text
Assets/
├── TwinSight/
│   ├── Editor/           # Scene builder, OpenXR configurator, Android CLI & control installers
│   ├── MaterialProfiles/ # MildSteel, Aluminium, StainlessSteel SheetMaterialProfile assets
│   ├── Materials/        # Machine, snap-zone, and environment materials
│   ├── Models/           # Bulankotron FBX model
│   ├── Prefabs/          # BulankotronInteractive prefab
│   ├── Runtime/          # Simulation, fault controller, XR/hand bridges, voice & Agnes AI trainer
│   └── Scenes/           # BulankotronLab.unity
├── XR/                   # OpenXR & XR General Settings
├── XRI/                  # XR Interaction Toolkit settings
├── Oculus/ & Plugins/    # Meta Quest Android manifest & configuration
Packages/                 # Unity package manifest & lockfile
ProjectSettings/          # Unity project, input, graphics, and build settings
QUEST_SETUP.md            # Quick Quest OpenXR build & runtime checklist
```

---

## Notes & Disclaimer

- This simulation is an engineering prototype for industrial XR training and AI-assisted maintenance workflows, not a manufacturer-certified operating manual.
- Keep API keys inside your Cloudflare Worker proxy; never embed secrets into Unity scenes, scripts, or APK builds.

