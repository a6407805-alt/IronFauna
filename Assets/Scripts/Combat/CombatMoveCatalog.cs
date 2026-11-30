using System;
using System.Collections.Generic;
using UnityEngine;
using IronFauna.Core;

namespace IronFauna.Combat
{
    public enum FightingStyle
    {
        Wrestling = 0,
        Boxing = 1,
        MuayThai = 2,
        KarateTKD = 3,
        JudoBJJ = 4,
        StreetMech = 5,
    }

    public enum MoveAnimKind
    {
        RushStrike = 0,
        UppercutLaunch = 1,
        FlurryCombo = 2,
        SpinKick = 3,
        HighKick = 4,
        FlyingKnee = 5,
        Dropkick = 6,
        LariatSpear = 7,
        SuplexThrow = 8,
        PowerbombSlam = 9,
        PiledriverDrop = 10,
        ChokeslamLift = 11,
        DDTSnap = 12,
        BackbreakerRack = 13,
        DivingDrop = 14,
        SubmissionLock = 15,
        PinCover = 16,
    }

    public sealed class CombatMoveDef
    {
        public string id;
        public string name;
        public FightingStyle style;
        public MoveAnimKind anim;
        public int cost;
        public int minLevel;
        public float damage;
        public float knockback;
        public float upwardLift;
        public float knockdownSec;
        public float staminaCost;
        public float range;
        public float limbTearMult = 1f;
        public bool setsUpPin;
        public bool isPinAction;
        public bool isSubmission;
        public string desc;
    }

    /// <summary>
    /// A player-crafted 3-stage custom special move (Opener -> Link -> Finisher) built in the Dojo
    /// and equippable into any of the 4 Special Menu combat slots!
    /// </summary>
    [Serializable]
    public class CustomSpecialMove
    {
        public string id;
        public string name = "IRON BREAKER";
        public string openerId = "flying_knee";
        public string linkId = "wing_chun_chain";
        public string finisherId = "powerbomb";
        public int vfxStyle; // 0=Plasma, 1=Cyan, 2=Frost, 3=Void, 4=Gold
    }

    /// <summary>
    /// Master Dojo catalog of 54 authentic Pro-Wrestling, Boxing, Muay Thai, Karate/TKD,
    /// Judo/BJJ, and Street/Mech combat moves + Custom Special helpers.
    /// </summary>
    public static class CombatMoveCatalog
    {
        public static readonly string[] StyleNames =
        {
            "WRESTLING", "BOXING", "MUAY THAI", "KARATE / TKD", "JUDO / BJJ", "STREET / MECH"
        };

        public static readonly string[] VfxNames =
        {
            "PLASMA FLAME", "CYBER SHOCK", "FROST SHATTER", "VOID CRUSH", "GOLD IMPACT"
        };

        public static Color VfxColor(int idx)
        {
            switch (Mathf.Abs(idx) % 5)
            {
                case 0: return IronFaunaPalette.PlasmaFlame;
                case 1: return IronFaunaPalette.CyanEnergy;
                case 2: return IronFaunaPalette.FrostCrystal;
                case 3: return IronFaunaPalette.VoidEnergy;
                default: return IronFaunaPalette.GoldTrim;
            }
        }

        public static Color StyleColor(FightingStyle style)
        {
            switch (style)
            {
                case FightingStyle.Wrestling:  return IronFaunaPalette.HazardYellow;
                case FightingStyle.Boxing:     return IronFaunaPalette.CrimsonFront;
                case FightingStyle.MuayThai:   return IronFaunaPalette.OrangeJointCore;
                case FightingStyle.KarateTKD:  return IronFaunaPalette.CyanEnergy;
                case FightingStyle.JudoBJJ:    return IronFaunaPalette.RaritySuperior;
                default:                       return IronFaunaPalette.RarityEpic;
            }
        }

        public static readonly string[] StarterMoveIds =
        {
            "pin_cover", "suplex", "dempsey_roll", "flying_knee"
        };

        public static readonly CombatMoveDef[] AllMoves =
        {
            // ===================== 1. PRO WRESTLING & GRAPPLING (18 MOVES) =====================
            M("pin_cover",       "PINFALL COVER (1-2-3)",  FightingStyle.Wrestling, MoveAnimKind.PinCover,        0,    0,  6f,  0f,  0f, 0.0f, 10f, 3.6f, 0.5f, false, true,  false, "Drop onto a downed foe to start a 3-count Pinfall!"),
            M("suplex",          "VERTICAL SUPLEX",        FightingStyle.Wrestling, MoveAnimKind.SuplexThrow,     0,    0, 26f,  5f,  4f, 3.6f, 24f, 3.2f, 1.0f, true,  false, false, "Hoist opponent straight overhead and arch backward into the mat. Pin setup!"),
            M("clothesline",     "CLOTHESLINE FROM HELL",  FightingStyle.Wrestling, MoveAnimKind.LariatSpear,   140,  0, 24f, 14f,  3f, 2.8f, 22f, 4.4f, 1.1f, true,  false, false, "Full-sprint steel lariat that flips foes inside-out."),
            M("ddt",             "SPIKE DDT",              FightingStyle.Wrestling, MoveAnimKind.DDTSnap,       180,  0, 28f,  4f,  2f, 3.8f, 25f, 3.0f, 1.2f, true,  false, false, "Front facelock snap driving skull straight into canvas. Pin setup!"),
            M("spear",           "SPEAR TACKLE",           FightingStyle.Wrestling, MoveAnimKind.LariatSpear,   240,  0, 30f, 16f,  3f, 3.6f, 28f, 5.4f, 1.1f, true,  false, false, "Explosive full-body shoulder spear cutting across the ring!"),
            M("backbreaker",     "SPINE BACKBREAKER",      FightingStyle.Wrestling, MoveAnimKind.BackbreakerRack, 260, 1, 31f,  3f,  2f, 3.5f, 26f, 3.0f, 1.4f, true,  false, false, "Slam opponent's chassis across your raised steel knee."),
            M("elbow_drop",      "ATOMIC ELBOW DROP",      FightingStyle.Wrestling, MoveAnimKind.DivingDrop,    280,  1, 32f,  6f,  2f, 3.9f, 28f, 4.2f, 1.2f, true,  false, false, "Vault skyward and drive a heavy steel elbow straight down!"),
            M("german_suplex",   "GERMAN SUPLEX",          FightingStyle.Wrestling, MoveAnimKind.SuplexThrow,   340,  1, 34f,  8f,  5f, 4.2f, 30f, 3.1f, 1.3f, true,  false, false, "Waistlock bridge slam launching opponent cleanly over your shoulders!"),
            M("chokeslam",       "CHOKESLAM FROM ABYSS",   FightingStyle.Wrestling, MoveAnimKind.ChokeslamLift, 420,  2, 38f,  7f,  5f, 4.4f, 32f, 3.3f, 1.3f, true,  false, false, "One-handed throat hoist high overhead into a seismic mat slam!"),
            M("stunner",         "IRON JAWBREAKER STUNNER",FightingStyle.Wrestling, MoveAnimKind.DDTSnap,       460,  2, 36f, 11f,  6f, 4.0f, 30f, 3.2f, 1.3f, true,  false, false, "Kick the gut, hook the head, and drop sitting to launch their jaw!"),
            M("hurricanrana",    "HURRICANRANA FLIP",      FightingStyle.Wrestling, MoveAnimKind.SpinKick,      480,  2, 30f, 13f,  5f, 3.7f, 28f, 4.0f, 1.0f, true,  false, false, "Acrobatic headscissors whip hurling heavyweights across the canvas!"),
            M("angle_slam",      "OLYMPIC SLAM",           FightingStyle.Wrestling, MoveAnimKind.SuplexThrow,   540,  3, 39f,  9f,  4f, 4.3f, 32f, 3.3f, 1.2f, true,  false, false, "Fireman's carry rotation slamming opponent flat on their back. Prime pin setup!"),
            M("frog_splash",     "FIVE-STAR FROG SPLASH",  FightingStyle.Wrestling, MoveAnimKind.DivingDrop,    620,  3, 44f,  8f,  3f, 4.6f, 36f, 5.2f, 1.3f, true,  false, false, "High-altitude soaring body splash shaking the entire ring!"),
            M("powerbomb",       "JACKKNIFE POWERBOMB",    FightingStyle.Wrestling, MoveAnimKind.PowerbombSlam, 750,  4, 48f,  9f,  5f, 4.8f, 38f, 3.3f, 1.5f, true,  false, false, "Lift opponent sky-high and detonate them spine-first into the steel!"),
            M("piledriver",      "TOMBSTONE PILEDRIVER",   FightingStyle.Wrestling, MoveAnimKind.PiledriverDrop,980,  5, 54f,  5f,  2f, 5.2f, 42f, 3.1f, 1.7f, true,  false, false, "Inverted head-first drop spike. Guaranteed massive knockdown for an instant 1-2-3 Pin!"),
            M("boston_crab",     "BOSTON CRAB LOCK",       FightingStyle.Wrestling, MoveAnimKind.SubmissionLock,380,  2, 34f,  2f,  1f, 3.8f, 28f, 3.2f, 1.6f, true,  false, true,  "Pin both legs and wrench the spine backward for heavy hydraulic torque!"),
            M("sharpshooter",    "SHARPSHOOTER SCORPION",  FightingStyle.Wrestling, MoveAnimKind.SubmissionLock,680,  4, 45f,  2f,  1f, 4.4f, 34f, 3.2f, 1.9f, true,  false, true,  "Cross-legged cloverleaf submission crushing leg servos and chassis!"),
            M("anaconda_vice",   "ANACONDA VICE",          FightingStyle.Wrestling, MoveAnimKind.SubmissionLock,520,  3, 40f,  2f,  1f, 4.0f, 30f, 3.1f, 1.7f, true,  false, true,  "Arm-trap mat choke draining hull & armor integrity fast!"),

            // ===================== 2. BOXING (8 MOVES) =====================
            M("dempsey_roll",    "DEMPSEY ROLL BARRAGE",   FightingStyle.Boxing,    MoveAnimKind.FlurryCombo,     0,    0, 25f,  7f,  2f, 2.0f, 22f, 3.4f, 1.1f, false, false, false, "Figure-8 bobbing weave unloading rapid left-right-left-right hooks!"),
            M("double_jab_cross","LIGHTNING 1-2-3 COMBO",  FightingStyle.Boxing,    MoveAnimKind.RushStrike,    120,  0, 22f,  8f,  2f, 1.8f, 18f, 3.6f, 1.0f, false, false, false, "Crisp snap double jab into a thunderous straight right cross."),
            M("liver_blow",      "LIVER RIP BODY HOOK",    FightingStyle.Boxing,    MoveAnimKind.RushStrike,    210,  0, 29f,  6f,  2f, 3.2f, 24f, 3.2f, 1.3f, true,  false, false, "Digging left hook beneath the rib plating that folds opponents onto the canvas!"),
            M("gazelle_punch",   "GAZELLE LEAPING HOOK",   FightingStyle.Boxing,    MoveAnimKind.UppercutLaunch,320,  1, 34f, 13f,  6f, 3.4f, 28f, 4.6f, 1.2f, true,  false, false, "Spring off bent legs into a soaring upward hook from mid-range!"),
            M("corkscrew_upper", "CORKSCREW UPPERCUT",     FightingStyle.Boxing,    MoveAnimKind.UppercutLaunch,390,  2, 37f, 10f,  8f, 3.6f, 30f, 3.3f, 1.4f, true,  false, false, "Twisting full-torque chin uppercut launching targets airborne!"),
            M("philly_counter",  "PHILLY SHELL COUNTER",   FightingStyle.Boxing,    MoveAnimKind.RushStrike,    450,  2, 35f, 12f,  3f, 3.1f, 24f, 3.6f, 1.3f, true,  false, false, "Shoulder roll slip straight into a pinpoint counter right hand."),
            M("tomahawk_over",   "TOMAHAWK OVERHAND",      FightingStyle.Boxing,    MoveAnimKind.LariatSpear,   580,  3, 43f, 16f,  4f, 4.0f, 34f, 4.2f, 1.4f, true,  false, false, "Arcing heavyweight overhand bomb smashing straight through guards!"),
            M("bolo_uppercut",   "CYCLONE BOLO PUNCH",     FightingStyle.Boxing,    MoveAnimKind.UppercutLaunch,740,  4, 49f, 14f,  9f, 4.3f, 36f, 3.8f, 1.6f, true,  false, false, "Sweeping windmill bolo uppercut tearing head plating skyward!"),

            // ===================== 3. MUAY THAI / KICKBOXING (7 MOVES) =====================
            M("flying_knee",     "FLYING TIGER KNEE",      FightingStyle.MuayThai,  MoveAnimKind.FlyingKnee,      0,    0, 27f, 10f,  5f, 3.0f, 24f, 4.6f, 1.2f, true,  false, false, "Launch across the gap with a devastating airborne steel knee!"),
            M("teep_launcher",   "TEEP FRONT PUSH KICK",   FightingStyle.MuayThai,  MoveAnimKind.HighKick,      150,  0, 21f, 18f,  3f, 2.5f, 18f, 4.2f, 0.9f, false, false, false, "Long-range piston push kick blasting rushers across the ring!"),
            M("switch_kick",     "SWITCH BODY ROUNDHOUSE", FightingStyle.MuayThai,  MoveAnimKind.HighKick,      240,  0, 30f, 12f,  3f, 2.9f, 24f, 4.1f, 1.3f, true,  false, false, "Whip-fast shin roundhouse cracking torso armor plates."),
            M("clinch_knees",    "PLUM CLINCH KNEE STORM", FightingStyle.MuayThai,  MoveAnimKind.FlurryCombo,   350,  1, 36f,  6f,  3f, 3.5f, 28f, 3.0f, 1.4f, true,  false, false, "Lock behind the neck and pump 4 brutal rising knee strikes!"),
            M("spinning_elbow",  "TOMAHAWK SPINNING ELBOW",FightingStyle.MuayThai,  MoveAnimKind.SpinKick,      440,  2, 39f, 11f,  4f, 3.8f, 30f, 3.6f, 1.6f, true,  false, false, "360-degree blindside spinning steel elbow slicing head armor!"),
            M("question_kick",   "QUESTION MARK HIGH KICK",FightingStyle.MuayThai,  MoveAnimKind.HighKick,      560,  3, 42f, 13f,  5f, 4.0f, 32f, 4.3f, 1.4f, true,  false, false, "Feint low, whip high over the guard directly into the visor!"),
            M("superman_elbow",  "SUPERMAN FLYING ELBOW",  FightingStyle.MuayThai,  MoveAnimKind.FlyingKnee,    720,  4, 48f, 15f,  5f, 4.4f, 35f, 5.2f, 1.6f, true,  false, false, "Soaring full-range lunge elbow drop crushing everything in front!"),

            // ===================== 4. KARATE / TAEKWONDO (7 MOVES) =====================
            M("crane_kick",      "CRANE SNAP KICK",        FightingStyle.KarateTKD, MoveAnimKind.HighKick,      160,  0, 26f, 11f,  5f, 2.9f, 22f, 4.0f, 1.1f, true,  false, false, "Balanced crane chamber snapping straight upward under the chin!"),
            M("spinning_back",   "SPINNING BACK THRUST",   FightingStyle.KarateTKD, MoveAnimKind.SpinKick,      260,  0, 32f, 19f,  4f, 3.5f, 26f, 4.3f, 1.3f, true,  false, false, "Piston-driven spinning heel thrust sending opponents flying!"),
            M("axe_kick",        "FALLING AXE KICK",       FightingStyle.KarateTKD, MoveAnimKind.HighKick,      340,  1, 35f,  6f,  2f, 4.0f, 28f, 3.9f, 1.5f, true,  false, false, "Overhead heel crescent chopping straight down to flatten foes for a pin!"),
            M("one_inch_palm",   "ONE-INCH SHOCK PALM",    FightingStyle.KarateTKD, MoveAnimKind.RushStrike,    460,  2, 38f, 22f,  4f, 3.8f, 28f, 3.1f, 1.4f, true,  false, false, "Zero-windup kinetic palm shockwave blowing targets clean off their feet!"),
            M("flying_side",     "FLYING SIDE KICK",       FightingStyle.KarateTKD, MoveAnimKind.Dropkick,      520,  3, 41f, 18f,  5f, 3.9f, 32f, 5.5f, 1.3f, true,  false, false, "Full-speed airborne horizontal side thrust across half the arena!"),
            M("tornado_540",     "540 TORNADO KICK",       FightingStyle.KarateTKD, MoveAnimKind.SpinKick,      690,  4, 47f, 15f,  7f, 4.3f, 35f, 4.6f, 1.5f, true,  false, false, "Airborne 540-degree double-spin whip kick unleashing a shockwave ring!"),
            M("dragon_upper",    "DRAGON RISING SHORYU",   FightingStyle.KarateTKD, MoveAnimKind.UppercutLaunch,880,  5, 53f, 12f, 11f, 4.7f, 38f, 3.8f, 1.7f, true,  false, false, "Leaping spinning rising fist launching heavy mechs straight into the rafters!"),

            // ===================== 5. JUDO / SAMBO / BJJ (7 MOVES) =====================
            M("osoto_gari",      "OSOTO GARI LEG REAP",    FightingStyle.JudoBJJ,   MoveAnimKind.DDTSnap,       180,  0, 25f,  6f,  3f, 3.8f, 22f, 3.2f, 1.1f, true,  false, false, "Sweep the plant leg out and drive opponent flat onto their back! Pin setup!"),
            M("seoi_nage",       "IPPON SEOI NAGE THROW",  FightingStyle.JudoBJJ,   MoveAnimKind.SuplexThrow,   290,  1, 33f, 12f,  5f, 4.1f, 26f, 3.2f, 1.2f, true,  false, false, "Classic Judo shoulder throw flipping foes head-over-heels onto the canvas!"),
            M("uchi_mata",       "UCHI MATA INNER THROW",  FightingStyle.JudoBJJ,   MoveAnimKind.SuplexThrow,   410,  2, 37f, 11f,  6f, 4.3f, 28f, 3.4f, 1.3f, true,  false, false, "High-hip inner thigh sweep catapulting heavy opponents straight down!"),
            M("rolling_thunder", "SAMBO ROLLING THUNDER",  FightingStyle.JudoBJJ,   MoveAnimKind.SpinKick,      530,  3, 42f, 14f,  5f, 4.0f, 32f, 4.8f, 1.4f, true,  false, false, "Somersault airborne heel strike crashing down like a meteor!"),
            M("flying_armbar",   "FLYING ARMBAR SNAP",     FightingStyle.JudoBJJ,   MoveAnimKind.SubmissionLock,610,  3, 44f,  3f,  2f, 4.2f, 32f, 3.8f, 2.0f, true,  false, true,  "Leap into an airborne arm-hyperextension tearing arm servos right off!"),
            M("kimura_lock",     "KIMURA SHOULDER CRANK",  FightingStyle.JudoBJJ,   MoveAnimKind.SubmissionLock,670,  4, 46f,  3f,  1f, 4.3f, 34f, 3.1f, 2.1f, true,  false, true,  "Double-wrist lock twisting the shoulder joint past structural failure!"),
            M("rear_naked",      "REAR NAKED HYDRAULIC CHOKE",FightingStyle.JudoBJJ,MoveAnimKind.SubmissionLock,820,  5, 52f,  2f,  1f, 4.8f, 36f, 3.1f, 1.8f, true,  false, true,  "Back-take power choke crushing neck cables until total shutdown!"),

            // ===================== 6. CAPOEIRA / KUNG FU / STREET / MECH (7 MOVES) =====================
            M("wing_chun_chain", "WING CHUN CHAIN FLURRY", FightingStyle.StreetMech, MoveAnimKind.FlurryCombo,   190,  0, 27f,  6f,  2f, 2.4f, 22f, 3.3f, 1.2f, false, false, false, "Blinding 8-hit centerline chain punch barrage shredding guard poise!"),
            M("drunken_sweep",   "DRUNKEN FIST LOW SWEEP", FightingStyle.StreetMech, MoveAnimKind.SpinKick,      250,  0, 26f,  7f,  3f, 3.7f, 22f, 3.9f, 1.1f, true,  false, false, "Unpredictable stumbling low spin-sweep dumping targets flat for a pin!"),
            M("meia_lua",        "CAPOEIRA MEIA LUA SPIN", FightingStyle.StreetMech, MoveAnimKind.SpinKick,      360,  1, 35f, 14f,  5f, 3.6f, 28f, 4.4f, 1.3f, true,  false, false, "Hand-planted sweeping crescent whip kick launching foes sideways!"),
            M("rocket_dropkick", "ROCKET MISSILE DROPKICK",FightingStyle.StreetMech, MoveAnimKind.Dropkick,      470,  2, 40f, 20f,  6f, 4.1f, 32f, 5.8f, 1.4f, true,  false, false, "Thruster-boosted dual-boot dropkick rocketing across the arena!"),
            M("piston_haymaker", "HYDRAULIC PISTON BOMB",  FightingStyle.StreetMech, MoveAnimKind.LariatSpear,   590,  3, 45f, 18f,  5f, 4.2f, 34f, 4.2f, 1.6f, true,  false, false, "Overpressured piston wind-up unleashing a shockwave haymaker!"),
            M("meteor_lariat",   "METEOR SPINNING LARIAT", FightingStyle.StreetMech, MoveAnimKind.LariatSpear,   760,  4, 50f, 19f,  6f, 4.5f, 36f, 4.8f, 1.6f, true,  false, false, "360-degree heavy steel arm lariat ripping clean through multi-foe crowds!"),
            M("seismic_stomp",   "SEISMIC REACTOR STOMP",  FightingStyle.StreetMech, MoveAnimKind.DivingDrop,    940,  5, 55f, 16f,  7f, 5.0f, 40f, 5.0f, 1.7f, true,  false, false, "Vault high and slam both boots down, flattening everyone nearby for an easy pin!"),
        };

        private static CombatMoveDef M(string id, string name, FightingStyle style, MoveAnimKind anim, int cost, int minLv,
            float dmg, float kb, float lift, float kdSec, float sta, float range, float tear,
            bool pinSetup, bool isPin, bool isSub, string desc)
        {
            return new CombatMoveDef
            {
                id = id, name = name, style = style, anim = anim, cost = cost, minLevel = minLv,
                damage = dmg, knockback = kb, upwardLift = lift, knockdownSec = kdSec,
                staminaCost = sta, range = range, limbTearMult = tear,
                setsUpPin = pinSetup, isPinAction = isPin, isSubmission = isSub, desc = desc,
            };
        }

        public static CombatMoveDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var m in AllMoves) if (m.id == id) return m;
            return null;
        }

        public static bool IsStarter(string id)
        {
            foreach (var s in StarterMoveIds) if (s == id) return true;
            return false;
        }

        /// <summary>Computes aggregate combat stats for a 3-stage user-created Custom Special Move.</summary>
        public static void ComputeCustomStats(CustomSpecialMove c, out float totalDmg, out float totalSta, out float maxKd, out bool pinSetup)
        {
            var m1 = Find(c != null ? c.openerId : null) ?? AllMoves[1];
            var m2 = Find(c != null ? c.linkId : null) ?? AllMoves[2];
            var m3 = Find(c != null ? c.finisherId : null) ?? AllMoves[13];
            // Scaled slightly so 3-stage custom combos feel epic without 1-shotting full-HP bosses
            totalDmg = Mathf.Round((m1.damage * 0.45f + m2.damage * 0.50f + m3.damage * 0.85f));
            totalSta = Mathf.Clamp(Mathf.Round((m1.staminaCost + m2.staminaCost + m3.staminaCost) * 0.58f), 32f, 75f);
            maxKd = Mathf.Max(m3.knockdownSec, 4.2f);
            pinSetup = m1.setsUpPin || m2.setsUpPin || m3.setsUpPin;
        }
    }
}
