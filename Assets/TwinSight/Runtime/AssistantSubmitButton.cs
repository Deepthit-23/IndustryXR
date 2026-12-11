using UnityEngine;
using UnityEngine.UI;

namespace TwinSight
{
    public sealed class AssistantSubmitButton : MonoBehaviour
    {
        public AgnesAssistantController assistant;
        Button button;

        void Awake()
        {
            button = GetComponent<Button>();
            if (!assistant) assistant = FindObjectOfType<AgnesAssistantController>();
            if (button) button.onClick.AddListener(Submit);
        }

        void OnDestroy()
        {
            if (button) button.onClick.RemoveListener(Submit);
        }

        public void Submit()
        {
            assistant?.SubmitDesktopTest();
        }
    }
}
