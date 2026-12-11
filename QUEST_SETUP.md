# TwinSight Quest setup

1. Let Unity finish resolving packages and compiling scripts.
2. Switch the build platform to Android.
3. Run `TwinSight > Configure Quest OpenXR`.
4. Open `Project Settings > XR Plug-in Management > Project Validation`, select Android, and apply `Fix All` where applicable.
5. Under Android OpenXR features, confirm Hand Tracking, Meta Hand Tracking Aim, Oculus Touch Controller Profile, and Meta/Oculus Quest support are enabled.
6. Open the generated `Assets/TwinSight/Scenes/BulankotronLab.unity` scene and run `TwinSight > Build Quest APK`. The APK is written to `Build/TwinSightQuest.apk`.

Runtime controls:

- Left thumbstick: move.
- Right thumbstick: turn.
- Thumb + index pinch beside a part: grab/operate; separate fingers: release.
- Controllers: touch a control with the controller tip, then hold trigger or grip to press, grab, or rotate it.
- Hold left thumb + middle fingertip for 0.6 seconds: start voice recording. Repeat to stop, transcribe, and ask the AI.
- Left controller X button: alternate voice toggle.
- Editor V key: desktop microphone test.

Before building, set the Agnes proxy address in `Assets/TwinSight/Resources/AgnesSettings` (see `server/agnes-proxy/README.md`). API keys stay in the Cloudflare Workers; never add one to Unity.
