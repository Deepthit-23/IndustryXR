using UnityEngine;

namespace TwinSight
{
    // The headset-specific gesture recognizer calls these methods. Speech-to-text
    // supplies final words through CompleteTranscription.
    public sealed class AssistantGestureBridge : MonoBehaviour
    {
        public AgnesAssistantController assistant;

        void Awake()
        {
            if (!assistant) assistant = FindObjectOfType<AgnesAssistantController>();
        }

        public void AssistantGestureRecognized()
        {
            if (assistant) assistant.SetStatus("AI · LISTENING");
        }

        public void CompleteTranscription(string words)
        {
            assistant?.SubmitWords(words);
        }

        public void CancelListening()
        {
            if (assistant) assistant.SetStatus("AI · WAITING FOR WORDS");
        }
    }
}
