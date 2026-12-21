using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Scene entry point App uses to run a match: creates the <see cref="MatchSim"/>, steps it every FixedUpdate at
    /// 60 Hz, registers Gameplay's contracts in <see cref="Services"/> and attaches the camera rig.
    /// Only the fixed step is set here; global time scale is never touched.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        public bool AttachCamera = true;
        /// <summary>
        /// While true the sim is not stepped: App holds it for the offline pause menu and until every LAN peer has
        /// loaded. This is the match's own flag; global time is never paused.
        /// </summary>
        public bool Hold;
        /// <summary>
        /// Step the sim every Nth fixed update with N × the fixed step (menu demo: 2 = 30 Hz, bots think at 10 Hz).
        /// Cosmetic matches only; real matches keep 1 (60 Hz, ARCHITECTURE 4).
        /// </summary>
        public int TickDivider = 1;
        int _sub;
        /// <summary>Ticks stepped since <see cref="Begin"/> (tests and diagnostics).</summary>
        public int TicksStepped { get; private set; }
        public MatchSim Sim { get; private set; }
        CameraRig _rig;

        /// <param name="privateEvents">
        /// A background match (menu demo): its events go to this hub and the match is not registered in
        /// <see cref="Services"/>, so HUD, Net, Audio, Vfx and stats never see it.
        /// </param>
        public MatchSim Begin(MatchRequest request, IReadOnlyList<SeatInfo> roster, NetRole role, MatchEventHub privateEvents = null)
        {
            End();
            Time.fixedDeltaTime = WorldConst.SimulationDt;
            Sim = new MatchSim(request, roster, role, transform, privateEvents);
            TicksStepped = 0;
            _sub = 0;
            _published = privateEvents == null;
            if (!_published) return Sim;
            Services.Register<IMatchView>(Sim);
            Services.Register<IUnitQuery>(Sim);
            Services.Register<IReplicaSource>(Sim);
            Services.Register<IReplicaTarget>(Sim);
            Services.Register<IEntityReplicaSource>(Sim);
            Services.Register<IEntityReplicaTarget>(Sim);
            Services.Register<IEventReplicaTarget>(Sim);
            Services.Register<IModeRules>(Sim.Rules);
            var cam = Camera.main;
            if (AttachCamera && cam != null && !request.MenuDemo)
            {
                _rig = cam.GetComponent<CameraRig>();
                if (_rig == null) _rig = cam.gameObject.AddComponent<CameraRig>();
                _rig.Bind(Sim);
            }
            return Sim;
        }

        public void End()
        {
            if (Sim == null) return;
            if (_published) Unpublish();
            if (_rig != null) _rig.Bind(null);
            Sim.Dispose();
            Sim = null;
        }

        bool _published;

        void Unpublish()
        {
            Services.Unregister<IMatchView>(Sim);
            Services.Unregister<IUnitQuery>(Sim);
            Services.Unregister<IReplicaSource>(Sim);
            Services.Unregister<IReplicaTarget>(Sim);
            Services.Unregister<IEntityReplicaSource>(Sim);
            Services.Unregister<IEntityReplicaTarget>(Sim);
            Services.Unregister<IEventReplicaTarget>(Sim);
            Services.Unregister(Sim.Rules);
        }

        void FixedUpdate()
        {
            if (Hold || Sim == null) return;
            int n = Mathf.Max(1, TickDivider);
            if (++_sub < n) return;
            _sub = 0;
            Sim.Step(Time.fixedDeltaTime * n);
            TicksStepped++;
        }

        void OnDestroy() => End();
    }
}
