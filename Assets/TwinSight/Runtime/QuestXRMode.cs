using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace TwinSight
{
    public sealed class QuestXRMode : MonoBehaviour
    {
        public Transform originRoot;
        public Camera xrCamera;
        public DesktopExperience desktopExperience;
        public Canvas trainingCanvas;
        public Transform panelAnchor;
        public Transform displayWall;
        public QuestVoiceInput voiceInput;
        public QuestAssistantPopup assistantPopup;
        public float fallbackPanelScale = .00145f;
        public float wallFill = .92f;
        public Vector3 wallUiLocalOffset = Vector3.zero;
        public Vector3 wallUiLocalEuler = Vector3.zero;
        public float wallUiScaleMultiplier = 1f;
        public Vector3 assistantPanelPosition = new Vector3(-.38f, .20f, 1.05f);
        public Vector3 assistantPanelEuler = Vector3.zero;
        public float assistantPanelScale = .00125f;
        public float wallSurfaceOffset = .07f;
        public bool previewXRUiInEditor = true;
        public bool previewAssistantInEditor = false;
        public float moveSpeed = 1.6f;
        public float turnSpeed = 65f;
        public float deadZone = .15f;

        InputDevice head;
        InputDevice leftController;
        InputDevice rightController;
        bool xrActive;
        bool voiceButtonWasPressed;
        bool closeButtonWasPressed;

        void Start()
        {
            xrActive = XRSettings.enabled;
#if UNITY_EDITOR
            if (!xrActive && previewXRUiInEditor)
            {
                PlaceCanvasInWorld();
                SetupAssistantPopup();
                if (previewAssistantInEditor && assistantPopup) assistantPopup.ShowPreview();
                return;
            }
#endif
            if (!xrActive) return;

            if (desktopExperience) desktopExperience.SetXRMode(true);
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var display in displays) if (!display.running) display.Start();

            var inputs = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(inputs);
            foreach (var input in inputs)
            {
                if (!input.running) input.Start();
                input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }

            head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            leftController = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            var controllers = gameObject.AddComponent<QuestControllerInteractionDriver>();
            controllers.xrOrigin = originRoot;
            controllers.hands = GetComponent<QuestHandInteractionDriver>();
            PlaceCanvasInWorld();
            SetupAssistantPopup();
        }

        void SetupAssistantPopup()
        {
            if (!assistantPopup) assistantPopup = GetComponent<QuestAssistantPopup>();
            if (!assistantPopup) assistantPopup = gameObject.AddComponent<QuestAssistantPopup>();
            assistantPopup.headLocalPosition = assistantPanelPosition;
            assistantPopup.headLocalEuler = assistantPanelEuler;
            assistantPopup.worldScale = assistantPanelScale;
            assistantPopup.Initialize(xrCamera, trainingCanvas, voiceInput);
        }

        void Update()
        {
            if (!xrActive || !originRoot || !xrCamera) return;
            RefreshDevices();

            Vector2 move;
            if (leftController.TryGetFeatureValue(CommonUsages.primary2DAxis, out move) && move.magnitude > deadZone)
            {
                Vector3 forward = Vector3.ProjectOnPlane(xrCamera.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.ProjectOnPlane(xrCamera.transform.right, Vector3.up).normalized;
                originRoot.position += (forward * move.y + right * move.x) * moveSpeed * Time.deltaTime;
            }

            Vector2 turn;
            if (rightController.TryGetFeatureValue(CommonUsages.primary2DAxis, out turn) && Mathf.Abs(turn.x) > deadZone)
                originRoot.RotateAround(xrCamera.transform.position, Vector3.up, turn.x * turnSpeed * Time.deltaTime);

            bool voiceButton;
            bool voicePressed = leftController.TryGetFeatureValue(CommonUsages.primaryButton, out voiceButton) && voiceButton;
            if (voicePressed && !voiceButtonWasPressed)
            {
                if (assistantPopup) assistantPopup.HandleXButton();
                else if (voiceInput) voiceInput.ToggleRecording();
            }
            voiceButtonWasPressed = voicePressed;

            bool closeButton;
            bool closePressed = leftController.TryGetFeatureValue(CommonUsages.secondaryButton, out closeButton) && closeButton;
            if (closePressed && !closeButtonWasPressed && assistantPopup) assistantPopup.Hide();
            closeButtonWasPressed = closePressed;
        }

        void LateUpdate()
        {
            if (!xrActive || !xrCamera) return;
            Vector3 position;
            Quaternion rotation;
            if (head.TryGetFeatureValue(CommonUsages.devicePosition, out position)) xrCamera.transform.localPosition = position;
            if (head.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation)) xrCamera.transform.localRotation = rotation;
        }

        void RefreshDevices()
        {
            if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!leftController.isValid) leftController = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!rightController.isValid) rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        void PlaceCanvasInWorld()
        {
            if (!trainingCanvas || !xrCamera) return;
            var rect = trainingCanvas.GetComponent<RectTransform>();
            trainingCanvas.renderMode = RenderMode.WorldSpace;
            trainingCanvas.worldCamera = xrCamera;
            // World-space text is rasterized at 1 pixel per unit by default and looks blurry when
            // the 1600x900 canvas is stretched across the wall; draw it at 3x instead.
            var scaler = trainingCanvas.GetComponent<CanvasScaler>();
            if (!scaler) scaler = trainingCanvas.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            if (!displayWall)
            {
                var wallObject = GameObject.Find("Training Display Wall");
                if (wallObject) displayWall = wallObject.transform;
            }
            if (panelAnchor && displayWall)
            {
                panelAnchor.position = displayWall.position + displayWall.forward * wallSurfaceOffset;
                panelAnchor.rotation = displayWall.rotation * Quaternion.Euler(0f, 180f, 0f);
            }
            rect.SetParent(panelAnchor ? panelAnchor : null, false);
            rect.sizeDelta = new Vector2(1600f, 900f);
            rect.anchorMin = new Vector2(.5f, .5f);
            rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            float panelScale = fallbackPanelScale;
            if (displayWall)
            {
                Vector3 wallSize = displayWall.lossyScale;
                panelScale = Mathf.Min(
                    Mathf.Abs(wallSize.x) / rect.sizeDelta.x,
                    Mathf.Abs(wallSize.y) / rect.sizeDelta.y) * Mathf.Clamp(wallFill, .1f, 1f);
            }
            rect.localScale = Vector3.one * Mathf.Max(.0001f, panelScale * Mathf.Max(.1f, wallUiScaleMultiplier));
            rect.localPosition = wallUiLocalOffset;
            rect.localEulerAngles = wallUiLocalEuler;
        }
    }
}
