using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace TwinSight
{
    // Sends questions and training reports to Agnes AI through the proxy in server/agnes-proxy.
    // Until AgnesSettings has a proxy URL, questions go to the older backup service, which is
    // labelled as a backup on screen.
    public sealed class AgnesAssistantController : MonoBehaviour
    {
        public MachineStateRegistry stateRegistry;
        public Text transcriptText;
        public Text responseText;
        public Text statusText;
        public InputField desktopTestInput;
        public QuestTextToSpeech speechOutput;
        [FormerlySerializedAs("proxyEndpoint")]
        [Tooltip("Backup /assistant endpoint. Its /transcribe route also handles speech-to-text, which Agnes does not offer. Never put an API key in this project.")]
        public string backupEndpoint = "";
        [Range(5, 60)] public int requestTimeoutSeconds = 30;

        string agnesUrl = "";
        DesktopExperience experience;

        public bool UsesAgnes => agnesUrl.Length > 0;
        string Brand => UsesAgnes ? "AGNES AI" : "BACKUP AI";
        string Speaker => UsesAgnes ? "AGNES\n" : "BACKUP ASSISTANT\n";

        [Serializable]
        sealed class ProxyRequest
        {
            public string question;
            public string machineState;
        }

        [Serializable]
        sealed class ProxyResponse
        {
            public string answer;
            public string highlight;
            public string error;
        }

        [Serializable]
        sealed class DebriefRequest
        {
            public string report;
        }

        [Serializable]
        sealed class TranscriptionResponse
        {
            public string text;
            public string error;
        }

        void Awake()
        {
            if (!stateRegistry) stateRegistry = FindObjectOfType<MachineStateRegistry>();
            if (!speechOutput) speechOutput = GetComponent<QuestTextToSpeech>();
            if (!speechOutput) speechOutput = gameObject.AddComponent<QuestTextToSpeech>();
            experience = FindAnyObjectByType<DesktopExperience>();
            var settings = Resources.Load<AgnesSettings>("AgnesSettings");
            if (settings) agnesUrl = (settings.proxyUrl ?? "").Trim().TrimEnd('/');
            SetStatus("AI · READY");
            if (transcriptText) transcriptText.text = "YOU\nAsk by voice or type a question below.";
            if (responseText) responseText.text = Speaker + (UsesAgnes
                ? "I'm Agnes, your maintenance trainer. Ask me about the machine or a fault and I'll show you where to look."
                : "Agnes AI is not connected yet. Set the proxy URL in Resources/AgnesSettings.");
        }

        public void SubmitDesktopTest()
        {
            if (!desktopTestInput) return;
            string words = desktopTestInput.text;
            desktopTestInput.text = "";
            SubmitWords(words);
        }

        // Speech-to-text and the desktop test field both pass final words here.
        public void SubmitWords(string words)
        {
            words = (words ?? "").Trim();
            if (words.Length == 0) return;
            if (transcriptText) transcriptText.text = "YOU\n" + words;
            StartCoroutine(RequestAnswer(words));
        }

        public void SubmitAudioWav(byte[] wavBytes)
        {
            if (wavBytes == null || wavBytes.Length == 0)
            {
                SetResult("AI · TRANSCRIPTION FAILED", "The recording contained no audio.");
                return;
            }
            StartCoroutine(RequestTranscription(wavBytes));
        }

        public void SetStatus(string value)
        {
            // Callers write "AI · ..." and the active service name is filled in here.
            if (statusText) statusText.text = value.StartsWith("AI ·") ? Brand + value.Substring(2) : value;
        }

        IEnumerator RequestTranscription(byte[] wavBytes)
        {
            string target = (backupEndpoint ?? "").Trim().Replace("/assistant", "/transcribe");
            if (target.Length == 0)
            {
                SetResult("AI · VOICE NOT CONFIGURED", "Speech-to-text is not set up. Type your question instead.");
                yield break;
            }
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormFileSection("file", wavBytes, "quest-question.wav", "audio/wav")
            };
            using (var request = UnityWebRequest.Post(target, form))
            {
                request.timeout = requestTimeoutSeconds;
                SetStatus("AI · TRANSCRIBING");
                yield return request.SendWebRequest();
                string body = request.downloadHandler != null ? request.downloadHandler.text : "";
                var parsed = Parse<TranscriptionResponse>(body);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string detail = parsed != null && !string.IsNullOrWhiteSpace(parsed.error) ? parsed.error : request.error;
                    SetResult("AI · TRANSCRIPTION FAILED", detail);
                    yield break;
                }
                string words = parsed != null ? (parsed.text ?? "").Trim() : "";
                if (words.Length == 0)
                {
                    SetResult("AI · TRANSCRIPTION FAILED", "No speech was recognized.");
                    yield break;
                }
                SubmitWords(words);
            }
        }

        IEnumerator RequestAnswer(string words)
        {
            string target = UsesAgnes ? agnesUrl + "/assistant" : (backupEndpoint ?? "").Trim();
            string state = stateRegistry ? stateRegistry.GetMachineStateJson() : "{\"error\":\"state registry unavailable\"}";
            return Send(target, JsonUtility.ToJson(new ProxyRequest { question = words, machineState = state }), "AI · THINKING");
        }

        // Agnes coaches the trainee after a scored exercise. The score itself never comes from the AI.
        public void RequestDebrief(string reportJson)
        {
            if (!UsesAgnes) return;
            if (transcriptText) transcriptText.text = "TRAINING REPORT\nExercise finished. Agnes is reviewing it.";
            var popup = FindAnyObjectByType<QuestAssistantPopup>();
            if (popup) popup.ShowPreview();
            StartCoroutine(Send(agnesUrl + "/debrief", JsonUtility.ToJson(new DebriefRequest { report = reportJson }), "AI · REVIEWING YOUR EXERCISE"));
        }

        IEnumerator Send(string target, string json, string busyStatus)
        {
            if (target.Length == 0)
            {
                SetResult("AI · NOT CONFIGURED", "Set the proxy URL in Resources/AgnesSettings.");
                yield break;
            }
            using (var request = new UnityWebRequest(target, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = requestTimeoutSeconds;
                request.SetRequestHeader("Content-Type", "application/json");
                SetStatus(busyStatus);
                yield return request.SendWebRequest();

                var parsed = Parse<ProxyResponse>(request.downloadHandler.text);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    SetResult("AI · REQUEST FAILED", parsed != null && !string.IsNullOrWhiteSpace(parsed.error) ? parsed.error : request.error);
                    yield break;
                }

                string answer = ToPlainText(parsed != null && !string.IsNullOrWhiteSpace(parsed.answer)
                    ? parsed.answer : "The proxy returned no answer.");
                SetResult("AI · READY", answer);
                if (speechOutput) speechOutput.Speak(answer);
                var part = FindComponentPart(parsed != null ? parsed.highlight : null);
                if (part && experience) experience.Select(part);
            }
        }

        // Component ids must match COMPONENTS in server/agnes-proxy/src/index.js.
        SelectablePart FindComponentPart(string component)
        {
            var machine = stateRegistry ? stateRegistry.machine : null;
            if (!machine || string.IsNullOrEmpty(component)) return null;
            var faults = machine.faults;
            Component target = null;
            switch (component)
            {
                case "motor": target = machine.motorPivot; break;
                case "rollers": target = machine.rollerPivots != null && machine.rollerPivots.Length > 0 ? machine.rollerPivots[0] : null; break;
                case "belt": target = faults ? faults.beltVisual : null; break;
                case "cable": target = !faults ? null : faults.CableConnected ? faults.connectedCable : faults.replacementCable; break;
                case "grip_handwheel": target = machine.handwheelPivot; break;
                case "rpm_knob": target = FindAnyObjectByType<RpmControlKnob>(); break;
                case "power_lever": target = FindAnyObjectByType<PowerLever>(); break;
                case "start_stop_button": target = FindAnyObjectByType<PhysicalMachineButton>(); break;
                case "material_selector": target = FindAnyObjectByType<MaterialSelector>(); break;
            }
            if (!target) return null;
            var part = target.GetComponentInChildren<SelectablePart>();
            return part ? part : target.GetComponentInParent<SelectablePart>();
        }

        // Gateways can return HTML error pages, which JsonUtility rejects with an exception.
        static T Parse<T>(string body) where T : class
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try { return JsonUtility.FromJson<T>(body); }
            catch (ArgumentException) { return null; }
        }

        void SetResult(string status, string response)
        {
            SetStatus(status);
            if (responseText) responseText.text = Speaker + ToPlainText(response);
        }

        public static string ToPlainText(string value)
        {
            string text = (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            text = Regex.Replace(text, @"```[^\n]*\n?", "");
            text = text.Replace("`", "");
            text = Regex.Replace(text, @"(?m)^\s{0,3}#{1,6}\s*", "");
            text = Regex.Replace(text, @"(?m)^\s*>\s?", "");
            text = Regex.Replace(text, @"(?m)^\s*[-+*]\s+", "");
            text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]+\)", "$1");
            text = Regex.Replace(text, @"</?(?:b|strong|i|em)>", "", RegexOptions.IgnoreCase);
            text = text.Replace("**", "").Replace("__", "").Replace("*", "");
            text = Regex.Replace(text, @"\n{3,}", "\n\n");
            return text.Trim();
        }
    }
}
