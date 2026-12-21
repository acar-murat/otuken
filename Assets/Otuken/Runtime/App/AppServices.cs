using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.App
{
    /// <summary>
    /// The registration rules of the composition root, apart from the scene objects so tests can compose the
    /// registry with fakes: one implementation per contract, owned by App. Per-match contracts (IMatchView,
    /// IUnitQuery, replicas, IModeRules) are registered by Gameplay's MatchRunner while a match runs, and the
    /// world (IWorldQuery, IWorldFx) by App for the map of that match.
    /// </summary>
    public static class AppServices
    {
        /// <summary>The engine-free, app-lifetime services: the match event hub and the bot brains.</summary>
        public static MatchEventHub RegisterEvents()
        {
            var hub = new MatchEventHub();
            Services.Register<IMatchEvents>(hub);
            return hub;
        }

        public static void RegisterBots(IBotController bots) => Services.Register(bots);

        /// <summary>Net's service is the bridge in every role (it reports Offline outside a room), the lobby and voice.</summary>
        public static void RegisterNet(INetBridge bridge, ILobbyService lobby, IVoiceChat voice)
        {
            Services.Register(bridge);
            if (lobby != null) Services.Register(lobby);
            if (voice != null) Services.Register(voice);
        }

        public static void RegisterOnline(IAccountService account, IStatsStore stats)
        {
            Services.Register(account);
            Services.Register(stats);
        }

        public static void RegisterWorld(IWorldQuery world, IWorldFx fx)
        {
            Services.Register(world);
            if (fx != null) Services.Register(fx);
        }

        public static void UnregisterWorld(IWorldQuery world, IWorldFx fx)
        {
            if (world != null) Services.Unregister(world);
            if (fx != null) Services.Unregister(fx);
        }

        /// <summary>App-lifetime contracts that must be registered after boot; names of the missing ones.</summary>
        public static List<string> MissingAtBoot()
        {
            var missing = new List<string>();
            void Need<T>() where T : class { if (!Services.TryGet<T>(out _)) missing.Add(typeof(T).Name); }
            Need<IMatchEvents>();
            Need<IBotController>();
            Need<ISettingsService>();
            Need<IModelLibrary>();
            Need<IUiBridge>();
            Need<IInputSource>();
            Need<INetBridge>();
            Need<ILobbyService>();
            Need<IAccountService>();
            Need<IStatsStore>();
            return missing;
        }

        /// <summary>Contracts a running match needs on top of the boot set (world plus Gameplay's own).</summary>
        public static List<string> MissingInMatch()
        {
            var missing = MissingAtBoot();
            void Need<T>() where T : class { if (!Services.TryGet<T>(out _)) missing.Add(typeof(T).Name); }
            Need<IWorldQuery>();
            Need<IMatchView>();
            Need<IUnitQuery>();
            Need<IReplicaSource>();
            Need<IReplicaTarget>();
            return missing;
        }
    }
}
