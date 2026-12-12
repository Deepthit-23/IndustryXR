using System;
using System.Collections.Generic;
using UnityEngine;

namespace TwinSight
{
    // Wraps Android's SpeechRecognizer, which Horizon OS v210+ supports on Quest. It returns
    // live words while the trainee talks and ends on its own when they stop, so there is no
    // recording upload. Android calls back on its UI thread; callbacks are queued and run in
    // Pump(), which the owner calls from Update().
    public sealed class AndroidSpeechRecognizer : IDisposable
    {
        public event Action Ready;
        public event Action<string> Partial;
        public event Action<string> Final;
        public event Action<int, string> Failed;

        public bool IsListening { get; private set; }

        readonly Queue<Action> pending = new Queue<Action>();

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject activity;
        AndroidJavaObject recognizer;
        Listener listener;

        sealed class Listener : AndroidJavaProxy
        {
            readonly AndroidSpeechRecognizer owner;
            public Listener(AndroidSpeechRecognizer target) : base("android.speech.RecognitionListener") { owner = target; }

            // Handling the raw Java arguments avoids type-matching problems with byte[] and Bundle.
            public override AndroidJavaObject Invoke(string methodName, AndroidJavaObject[] args)
            {
                switch (methodName)
                {
                    case "onReadyForSpeech": owner.Post(() => owner.Ready?.Invoke()); return null;
                    case "onPartialResults": { string words = FirstResult(args); owner.Post(() => owner.Partial?.Invoke(words)); return null; }
                    case "onResults": { string words = FirstResult(args); owner.Post(() => owner.Finish(words)); return null; }
                    case "onError": { int code = args != null && args.Length > 0 && args[0] != null ? args[0].Call<int>("intValue") : -1; owner.Post(() => owner.Fail(code)); return null; }
                    case "onBeginningOfSpeech":
                    case "onRmsChanged":
                    case "onBufferReceived":
                    case "onEndOfSpeech":
                    case "onEvent":
                    case "onSegmentResults":
                    case "onEndOfSegmentedSession":
                    case "onLanguageDetection":
                        return null;
                }
                return base.Invoke(methodName, args);
            }

            static string FirstResult(AndroidJavaObject[] args)
            {
                try
                {
                    if (args == null || args.Length == 0 || args[0] == null) return "";
                    using (var list = args[0].Call<AndroidJavaObject>("getStringArrayList", "results_recognition"))
                        return list != null && list.Call<int>("size") > 0 ? list.Call<string>("get", 0) ?? "" : "";
                }
                catch (Exception) { return ""; }
            }
        }

        public static bool IsAvailable
        {
            get
            {
                try
                {
                    using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var speech = new AndroidJavaClass("android.speech.SpeechRecognizer"))
                        return activity != null && speech.CallStatic<bool>("isRecognitionAvailable", activity);
                }
                catch (Exception) { return false; }
            }
        }

        public void Start()
        {
            if (IsListening) return;
            IsListening = true;
            if (activity == null)
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            if (listener == null) listener = new Listener(this);
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    if (recognizer == null)
                    {
                        using (var speech = new AndroidJavaClass("android.speech.SpeechRecognizer"))
                            recognizer = speech.CallStatic<AndroidJavaObject>("createSpeechRecognizer", activity);
                        recognizer.Call("setRecognitionListener", listener);
                    }
                    using (var intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH"))
                    {
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form").Dispose();
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE", "en-US").Dispose();
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PARTIAL_RESULTS", true).Dispose();
                        recognizer.Call("startListening", intent);
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("TwinSight speech recognizer could not start: " + exception.Message);
                    Post(() => Fail(5));
                }
            }));
        }

        // Ends the session early; the final words still arrive through Final.
        public void Stop()
        {
            if (!IsListening || recognizer == null) return;
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() => recognizer.Call("stopListening")));
        }

        public void Cancel()
        {
            if (!IsListening) return;
            IsListening = false;
            if (recognizer != null) activity.Call("runOnUiThread", new AndroidJavaRunnable(() => recognizer.Call("cancel")));
        }

        public void Dispose()
        {
            IsListening = false;
            if (activity == null || recognizer == null) return;
            var old = recognizer;
            recognizer = null;
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() => { old.Call("destroy"); old.Dispose(); }));
        }

        void ResetAfterDisconnect()
        {
            // ERROR_SERVER_DISCONNECTED needs a fresh recognizer before the next session.
            Dispose();
        }
#else
        public static bool IsAvailable => false;
        public void Start() { Post(() => Fail(5)); }
        public void Stop() { }
        public void Cancel() { IsListening = false; }
        public void Dispose() { IsListening = false; }
        void ResetAfterDisconnect() { }
#endif

        void Post(Action action) { lock (pending) pending.Enqueue(action); }

        public void Pump()
        {
            while (true)
            {
                Action next;
                lock (pending)
                {
                    if (pending.Count == 0) return;
                    next = pending.Dequeue();
                }
                next();
            }
        }

        void Finish(string words)
        {
            if (!IsListening) return;
            IsListening = false;
            Final?.Invoke((words ?? "").Trim());
        }

        void Fail(int code)
        {
            if (!IsListening && code != 5) return;
            IsListening = false;
            if (code == 11) ResetAfterDisconnect();
            Failed?.Invoke(code, Describe(code));
        }

        // SpeechRecognizer.ERROR_* codes.
        public static string Describe(int code)
        {
            switch (code)
            {
                case 1: case 2: return "No internet connection for speech recognition.";
                case 3: return "The microphone could not start.";
                case 4: return "The speech service had a problem. Try again.";
                case 5: return "Speech recognition is not available on this headset.";
                case 6: return "No speech heard. Try again.";
                case 7: return "Didn't catch that. Try again.";
                case 8: return "The speech service is busy. Try again in a moment.";
                case 9: return "Microphone permission is needed.";
                case 11: return "The speech service disconnected. Try again.";
                case 12: case 13: return "This language is not supported.";
                default: return "Speech recognition failed (" + code + ").";
            }
        }

        // Errors that mean this headset cannot use the recognizer at all, so the old recording path should be used.
        public static bool MeansUnavailable(int code) { return code == 5 || code == 12 || code == 13; }
    }
}
