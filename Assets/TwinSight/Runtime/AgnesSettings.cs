using UnityEngine;

namespace TwinSight
{
    // Lives in a Resources folder so the server address can change without editing the scene.
    public sealed class AgnesSettings : ScriptableObject
    {
        [Tooltip("Address of the deployed proxy in server/agnes-proxy, for example https://twinsight-agnes-proxy.NAME.workers.dev. Never put an API key here.")]
        public string proxyUrl = "";
    }
}
