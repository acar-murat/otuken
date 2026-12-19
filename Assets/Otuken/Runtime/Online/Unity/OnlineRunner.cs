using System;
using System.IO;
using UnityEngine;

namespace Otuken.Online
{
    /// <summary>
    /// Builds and drives the Online module. App creates it once at boot and registers the services:
    /// <code>
    /// var online = OnlineRunner.Create();
    /// Services.Register&lt;IAccountService&gt;(online.Account);
    /// Services.Register&lt;IStatsStore&gt;(online.Stats);
    /// </code>
    /// Without the generated backend config the account service stays offline and stats stay on the device.
    /// </summary>
    public sealed class OnlineRunner : MonoBehaviour
    {
        /// <summary>Resources path of the JSON that CI writes from repository secrets (git-ignored).</summary>
        public const string ConfigResource = "Otuken/online-config";
        public const string AccountFile = "account.bin";

        const float TickInterval = 1f;
        const float FlushInterval = 60f;

        public AccountService Account { get; private set; }
        public LocalStatsStore Stats { get; private set; }

        float _nextTick, _nextFlush;

        public static OnlineRunner Create(Transform parent = null)
        {
            var go = new GameObject("Online");
            if (parent != null) go.transform.SetParent(parent, false);
            else DontDestroyOnLoad(go);
            var runner = go.AddComponent<OnlineRunner>();
            runner.Init();
            return runner;
        }

        void Init()
        {
            if (Account != null) return;
            var config = LoadConfig();
            var dir = Application.persistentDataPath;
            Account = new AccountService(
                config,
                new UnityHttpTransport(),
                new EncryptedFileSecretStore(Path.Combine(dir, AccountFile), DeviceSecret()),
                () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0,
                Log);
            Stats = new LocalStatsStore(new DirectoryTextStore(dir), Account, Log);
            Account.AccountChanged += () => _ = Stats.FlushAsync();
            Log(config == null ? "no backend config: offline mode" : "backend configured");
        }

        void Awake() => Init();

        void Start() => _ = Account.RestoreAsync();

        void Update()
        {
            var t = Time.unscaledTime;
            if (t >= _nextTick)
            {
                _nextTick = t + TickInterval;
                _ = Account.TickAsync();
            }
            if (t >= _nextFlush)
            {
                _nextFlush = t + FlushInterval;
                _ = Stats.FlushAsync();
            }
        }

        // Phones suspend the app for hours: check the token as soon as it comes back.
        void OnApplicationPause(bool paused)
        {
            if (!paused) _nextTick = 0;
        }

        static BackendConfig LoadConfig()
        {
            var asset = Resources.Load<TextAsset>(ConfigResource);
            if (asset == null) return null;
            var config = BackendConfig.Parse(asset.text);
            Resources.UnloadAsset(asset);
            return config;
        }

        /// <summary>Binds the encrypted session file to this device and app (see EncryptedFileSecretStore limits).</summary>
        static string DeviceSecret()
        {
            var id = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(id) || id == SystemInfo.unsupportedIdentifier) id = SystemInfo.deviceName;
            return id + "|" + Application.identifier;
        }

        static void Log(string message) => Debug.Log("[OTUKEN] online " + message);
    }
}
