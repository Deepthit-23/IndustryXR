using UnityEngine;
using UnityEngine.UI;

namespace TwinSight
{
    public sealed class QuestAssistantPopup : MonoBehaviour
    {
        public Vector3 headLocalPosition = new Vector3(-.38f, .20f, 1.05f);
        public Vector3 headLocalEuler = Vector3.zero;
        public float worldScale = .00125f;

        Camera xrCamera;
        QuestVoiceInput voiceInput;
        RectTransform assistantPanel;
        RectTransform popupRoot;

        public bool IsVisible => assistantPanel && assistantPanel.gameObject.activeSelf;

        public void Initialize(Camera camera, Canvas trainingCanvas, QuestVoiceInput voice)
        {
            xrCamera = camera;
            voiceInput = voice;
            if (!xrCamera || !trainingCanvas || assistantPanel) return;

            foreach (var candidate in trainingCanvas.GetComponentsInChildren<RectTransform>(true))
                if (candidate.name == "AI Assistant") { assistantPanel = candidate; break; }
            if (!assistantPanel) return;

            var popup = new GameObject("AI Assistant Popup Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            popupRoot = popup.GetComponent<RectTransform>();
            popupRoot.SetParent(xrCamera.transform, false);
            popupRoot.sizeDelta = new Vector2(540f, 400f);
            popupRoot.pivot = new Vector2(.5f, .5f);
            popupRoot.localPosition = headLocalPosition;
            popupRoot.localEulerAngles = headLocalEuler;
            popupRoot.localScale = Vector3.one * worldScale;

            var popupCanvas = popup.GetComponent<Canvas>();
            popupCanvas.renderMode = RenderMode.WorldSpace;
            popupCanvas.worldCamera = xrCamera;
            popupCanvas.sortingOrder = 200;
            popup.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

            assistantPanel.SetParent(popupRoot, false);
            assistantPanel.anchorMin = assistantPanel.anchorMax = new Vector2(.5f, .5f);
            assistantPanel.pivot = new Vector2(.5f, .5f);
            assistantPanel.anchoredPosition = Vector2.zero;
            assistantPanel.sizeDelta = new Vector2(520f, 380f);
            ArrangeContent();
            assistantPanel.gameObject.SetActive(false);
        }

        void ArrangeContent()
        {
            var assistant = voiceInput ? voiceInput.assistant : null;
            if (!assistant) return;
            Place(assistant.statusText, new Vector2(20f, -18f), new Vector2(480f, 28f));
            Place(assistant.transcriptText, new Vector2(20f, -62f), new Vector2(480f, 72f));
            Place(assistant.responseText, new Vector2(20f, -142f), new Vector2(480f, 205f));
            if (assistant.responseText)
            {
                assistant.responseText.horizontalOverflow = HorizontalWrapMode.Wrap;
                assistant.responseText.verticalOverflow = VerticalWrapMode.Overflow;
            }
            if (assistant.desktopTestInput) assistant.desktopTestInput.gameObject.SetActive(false);
            Transform ask = assistantPanel.Find("Ask");
            if (ask) ask.gameObject.SetActive(false);
        }

        static void Place(Text text, Vector2 position, Vector2 size)
        {
            if (!text) return;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public void HandleXButton()
        {
            if (!IsVisible)
            {
                assistantPanel.gameObject.SetActive(true);
                if (voiceInput) voiceInput.ToggleRecording();
                return;
            }
            if (voiceInput) voiceInput.ToggleRecording();
        }

        public void ShowPreview() { if (assistantPanel) assistantPanel.gameObject.SetActive(true); }

        public void Hide()
        {
            if (voiceInput && voiceInput.IsRecording) voiceInput.CancelRecording();
            if (assistantPanel) assistantPanel.gameObject.SetActive(false);
        }
    }
}
