using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Brawl;
using IronFauna.Clamshell;
using IronFauna.Gameplay;
using IronFauna.Pilots;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// Zero-control sparring brain for one robot in the title-screen pit. Wraps the fight AI (<see cref="MechBoxerAI"/>
    /// in sparring mode: boxing combos, teeps, roundhouses, elbows, clinch knees; grabs become short clinches) and adds
    /// the pit's choreography: walk to your corner and square up between rounds, fight on the bell, back off to your
    /// corner after a knockdown. Skill comes from the robot's gear score (parts, upgrades, chips, level).
    /// On party members' PCs the robot is a network puppet and this brain stays off.
    /// </summary>
    public sealed class LobbyPitBrawlerAI : MonoBehaviour
    {
        public enum Order { HoldCorner, Fight, Stand }

        public int ownerId = -1;        // party member id (-1 = the house sparring bot)
        public int corner;              // 0 blue, 1 red, 2-3 neutral
        public string displayName = "";
        public string clan = "";
        public float gear = 1f;
        public bool puppet;

        public MechBoxer Ghost { get; private set; }
        public MechBoxerAI Brain { get; private set; }
        public MechRagdoll Body { get; private set; }
        public GameObject BodyGo { get; private set; }
        /// <summary>What the cameras and coaches follow: the physical pelvis.</summary>
        public Transform Focus => Body != null && Body.Pelvis != null ? Body.Pelvis.transform : transform;
        public float Hull01 => Body != null && Body.maxHealth > 0f ? Mathf.Clamp01(Body.health / Body.maxHealth) : 1f;

        private Order _order = Order.HoldCorner;
        private Transform _worldFrame;

        /// <summary>
        /// Builds a sparring robot (animated ghost + active-ragdoll body) the way the brawl spawns fighters, tuned for the
        /// pit: small ring clamp, squared up across the ring, clinch-only grapples, the owner's pilot upgrades applied.
        /// </summary>
        public static LobbyPitBrawlerAI Spawn(Transform parent, string name, MechLoadout loadout, PilotProfile pilot, Vector3 pos, float yaw, bool puppet)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            var l = loadout != null ? loadout.Clone() : MechLoadout.Default();
            l.legPose = LegPosePreset.Pose1_HumanLeg;

            var ghostGo = new GameObject(name + "_PitGhost");
            ghostGo.transform.SetParent(parent, false);
            ghostGo.transform.SetPositionAndRotation(pos, rot);
            var gb = ghostGo.AddComponent<MechClamshellBuilder>();
            gb.buildOnStart = false;
            gb.ApplyLoadout(l);
            gb.legPose = LegPosePreset.Pose1_HumanLeg;
            gb.RebuildMech();
            ghostGo.AddComponent<MechGaitAnimator>();
            var ghost = ghostGo.AddComponent<MechBoxer>();
            ghost.followGround = true;
            ghost.ringHalfSize = LobbyPitArena.RingHalf - 0.9f;
            ghost.arenaRadius = 0f;
            ghost.minDistance = 2.3f;
            ghost.lockOnRange = 15f;   // square up across the ring from the corners
            var ai = ghostGo.AddComponent<MechBoxerAI>();
            ai.sparring = true;
            ai.edgeHalfSize = LobbyPitArena.RingHalf - 1.3f;

            var physGo = new GameObject(name + "_Pit");
            physGo.transform.SetParent(parent, false);
            physGo.transform.SetPositionAndRotation(pos, rot);
            var pb = physGo.AddComponent<MechClamshellBuilder>();
            pb.buildOnStart = false;
            pb.ApplyLoadout(l);
            pb.legPose = LegPosePreset.Pose1_HumanLeg;
            pb.RebuildMech();
            var body = physGo.AddComponent<MechRagdoll>();
            body.team = 0;
            body.Build(pb, ghost);
            body.ApplyLoadoutStats(l, 1f);
            if (pilot != null) PilotUpgrades.ApplyToFighter(pilot, body);
            body.clinchOnly = true;

            var me = ghostGo.AddComponent<LobbyPitBrawlerAI>();
            me.displayName = name;
            me.Ghost = ghost;
            me.Brain = ai;
            me.Body = body;
            me.BodyGo = physGo;
            me.puppet = puppet;
            if (puppet)
            {
                ai.enabled = false;
                ghost.enabled = false;
                var gait = ghostGo.GetComponent<MechGaitAnimator>();
                if (gait != null) gait.enabled = false;
                body.EnterNetPuppet();
            }
            return me;
        }

        /// <summary>Gear score 1 = default robot: weak builds spar sloppily, upgraded ones read and punish.</summary>
        public void Configure(float gearScore)
        {
            gear = gearScore;
            if (Brain != null) Brain.skill = Mathf.Clamp(0.4f + (gearScore - 1f) * 0.55f, 0.3f, 0.88f);
        }

        public void SetOrder(Order o)
        {
            _order = o;
            if (puppet || Brain == null) return;
            Brain.enabled = o == Order.Fight;
            if (Ghost != null)
            {
                Ghost.intent.move = Vector2.zero;
                Ghost.intent.guard = false;
                Ghost.intent.grab = false;
                Ghost.intent.punch = PunchType.None;
                Ghost.moveReference = o == Order.Fight ? null : WorldFrame();
            }
        }

        public Order CurrentOrder => _order;

        private Transform WorldFrame()
        {
            if (_worldFrame == null)
            {
                _worldFrame = new GameObject("PitWorldFrame").transform;
                _worldFrame.SetParent(transform.parent, false);
                _worldFrame.rotation = Quaternion.identity;
            }
            return _worldFrame;
        }

        private void Update()
        {
            if (puppet || Ghost == null || _order == Order.Fight) return;
            if (_order == Order.Stand) { Ghost.intent.move = Vector2.zero; return; }
            // walk back to the corner (moveReference is the world frame: move.x = world x, move.y = world z)
            Vector3 to = LobbyPitArena.CornerSpot(corner) - Ghost.transform.position;
            to.y = 0f;
            float d = to.magnitude;
            Ghost.intent.move = d > 0.45f ? new Vector2(to.x, to.z) / d * Mathf.Clamp01(d * 0.8f) : Vector2.zero;
            Ghost.intent.guard = false;
        }

        private void OnDestroy()
        {
            if (_worldFrame != null) Destroy(_worldFrame.gameObject);
            if (BodyGo != null) Destroy(BodyGo);
        }
    }
}
