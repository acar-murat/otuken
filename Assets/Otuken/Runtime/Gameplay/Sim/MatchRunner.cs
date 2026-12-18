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
        public MatchSim Sim { get; private set; }
        CameraRig _rig;

        public MatchSim Begin(MatchRequest request, IReadOnlyList<SeatInfo> roster, NetRole role)
        {
            End();
            Time.fixedDeltaTime = WorldConst.SimulationDt;
            Sim = new MatchSim(request, roster, role, transform);
            Services.Register<IMatchView>(Sim);
            Services.Register<IUnitQuery>(Sim);
            Services.Register<IReplicaSource>(Sim);
            Services.Register<IReplicaTarget>(Sim);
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
            Services.Unregister<IMatchView>(Sim);
            Services.Unregister<IUnitQuery>(Sim);
            Services.Unregister<IReplicaSource>(Sim);
            Services.Unregister<IReplicaTarget>(Sim);
            Services.Unregister(Sim.Rules);
            if (_rig != null) _rig.Bind(null);
            Sim.Dispose();
            Sim = null;
        }

        void FixedUpdate()
        {
            Sim?.Step(Time.fixedDeltaTime);
        }

        void OnDestroy() => End();
    }
}
