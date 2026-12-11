using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TwinSight
{
    public sealed class QuestVoiceInput : MonoBehaviour
    {
        public AgnesAssistantController assistant;
        public int sampleRate = 16000;
        public int maximumSeconds = 15;
        AudioClip recording;
        bool recordingNow;
        bool waitingForPermission;
        public bool IsRecording => recordingNow;

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame && !DesktopExperience.IsTyping) ToggleRecording();
            if (recordingNow && recording && Microphone.GetPosition(null) >= recording.samples - 128) StopAndSubmit();
        }

        public void ToggleRecording()
        {
            if (waitingForPermission) return;
            if (recordingNow) StopAndSubmit();
            else StartCoroutine(BeginRecording());
        }

        IEnumerator BeginRecording()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                waitingForPermission = true;
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                float timeout = Time.realtimeSinceStartup + 12f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone) && Time.realtimeSinceStartup < timeout) yield return null;
                waitingForPermission = false;
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                {
                    if (assistant) assistant.SetStatus("AI · MICROPHONE PERMISSION REQUIRED");
                    yield break;
                }
            }
#else
            yield return null;
#endif
            if (Microphone.devices.Length == 0)
            {
                if (assistant) assistant.SetStatus("AI · NO MICROPHONE FOUND");
                yield break;
            }
            recording = Microphone.Start(null, false, maximumSeconds, sampleRate);
            recordingNow = recording != null;
            if (assistant) assistant.SetStatus(recordingNow ? "AI · LISTENING — PRESS X AGAIN TO SEND" : "AI · MICROPHONE COULD NOT START");
        }

        public void CancelRecording()
        {
            if (!recordingNow) return;
            Microphone.End(null);
            recordingNow = false;
            if (recording) Destroy(recording);
            recording = null;
            if (assistant) assistant.SetStatus("AI · CLOSED");
        }

        void StopAndSubmit()
        {
            if (!recordingNow || !recording) return;
            int samplePosition = Mathf.Max(0, Microphone.GetPosition(null));
            Microphone.End(null);
            recordingNow = false;
            if (samplePosition < sampleRate / 4)
            {
                if (assistant) assistant.SetStatus("AI · RECORDING TOO SHORT");
                Destroy(recording); recording = null; return;
            }
            float[] samples = new float[samplePosition * recording.channels];
            recording.GetData(samples, 0);
            byte[] wav = EncodeWav(samples, recording.channels, recording.frequency);
            Destroy(recording); recording = null;
            if (assistant) assistant.SubmitAudioWav(wav);
        }

        static byte[] EncodeWav(float[] samples, int channels, int frequency)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                int dataLength = samples.Length * 2;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + dataLength);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1);
                writer.Write((short)channels); writer.Write(frequency); writer.Write(frequency * channels * 2);
                writer.Write((short)(channels * 2)); writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(dataLength);
                for (int i = 0; i < samples.Length; i++) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
                return stream.ToArray();
            }
        }
    }
}
