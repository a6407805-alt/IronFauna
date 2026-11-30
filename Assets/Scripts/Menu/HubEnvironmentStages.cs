using UnityEngine;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Menu.Lobby;
using IronFauna.Pilots;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated 3D Hub Environments for IronFauna's distinct station screens:
    /// 1. Storage Locker Room (z = -1200): Heavy industrial steel armor lockers & workbench for LOCKER.
    /// 2. Outside Back Alley (z = -1600): Wet alleyway with flickering lamp, glowing contraband crate & dealer for BLK MKT.
    /// 3. IronNet Trade Computer Desk (z = -2000): Pit comms office where your Coach sits at a triple-monitor
    ///    internet computer workstation typing and browsing online parts trades for TRADE.
    /// 4. Coach Customization Studio (z = -2400): Brightly lit spotlight turntable where your live 3D Coach stands
    ///    and updates in real time as you customize suit, skin, headgear, eyewear, gear, and trim for COACH.
    /// </summary>
    public sealed class HubEnvironmentStages : MonoBehaviour
    {
        public static readonly Vector3 LockerOrigin = new Vector3(0f, 0f, -1200f);
        public static readonly Vector3 AlleyOrigin  = new Vector3(0f, 0f, -1600f);
        public static readonly Vector3 TradeOrigin  = new Vector3(0f, 0f, -2000f);
        public static readonly Vector3 CoachOrigin  = new Vector3(0f, 0f, -2400f);

        public enum Mode { None, LockerRoom, BackAlley, TradeDesk, CoachStudio }

        private GameObject _lockerRoot;
        private GameObject _alleyRoot;
        private GameObject _tradeRoot;
        private GameObject _coachRoot;

        private Light _alleyFlickerLight;
        private Transform _dealerHead;
        private Transform _crateGlow;

        private RingsideCoach _tradeCoach;
        private Transform _routerBeacon;
        private Transform _screenPulse;

        private RingsideCoach _studioCoach;
        private Transform _studioTurntable;
        private float _studioSpinAngle;

        private Camera _cam;
        private Mode _mode = Mode.None;

        public static HubEnvironmentStages Build()
        {
            var go = new GameObject("HubEnvironmentStages");
            var h = go.AddComponent<HubEnvironmentStages>();
            h.BuildLockerRoom();
            h.BuildBackAlley();
            h.BuildTradeDesk();
            h.BuildCoachStudio();
            h.ExitView();
            return h;
        }

        public void SyncCoachAppearance(PilotProfile pilot)
        {
            if (pilot == null) return;
            if (_tradeCoach != null)
            {
                _tradeCoach.RebuildLook(pilot.coachSuit, pilot.coachSkin, pilot.coachHat, pilot.coachEyewear, pilot.coachGear, pilot.coachAccent);
                _tradeCoach.SetBaseMood(RingsideCoach.Mood.Computer);
            }
            if (_studioCoach != null)
            {
                _studioCoach.RebuildLook(pilot.coachSuit, pilot.coachSkin, pilot.coachHat, pilot.coachEyewear, pilot.coachGear, pilot.coachAccent);
                _studioCoach.SetBaseMood(RingsideCoach.Mood.Showcase);
            }
        }

        private void BuildLockerRoom()
        {
            _lockerRoot = new GameObject("StorageLockerRoom");
            _lockerRoot.transform.SetParent(transform, false);
            _lockerRoot.transform.position = LockerOrigin;
            var root = _lockerRoot.transform;

            var floor = Box(root, "LockerFloor", new Vector3(0f, -0.25f, 0f), new Vector3(24f, 0.5f, 24f), IronFaunaPalette.StudioFloor);
            floor.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.StudioFloor);
            var backWall = Box(root, "LockerBackWall", new Vector3(0f, 4.5f, 3.6f), new Vector3(22f, 9f, 0.5f), IronFaunaPalette.PitWall);
            backWall.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.PitWall);
            Box(root, "SafetyStripe", new Vector3(0f, 0.9f, 3.32f), new Vector3(22f, 0.22f, 0.04f), IronFaunaPalette.HazardYellow);

            // Row of 6 tall heavy industrial armor storage lockers along the wall (center locker wide open with glowing part shelves!)
            for (int i = 0; i < 6; i++)
            {
                float x = -3.8f + i * 1.58f;
                bool open = i == 3 || i == 4;
                var lkr = new GameObject("ArmorLocker_" + i).transform;
                lkr.SetParent(root, false);
                lkr.localPosition = new Vector3(x, 0f, 2.4f);

                // Locker steel carcass
                Box(lkr, "Body", new Vector3(0f, 1.9f, 0.35f), new Vector3(1.42f, 3.8f, 0.9f), IronFaunaPalette.GunmetalFrame);
                Box(lkr, "TopTrim", new Vector3(0f, 3.88f, 0.25f), new Vector3(1.48f, 0.16f, 1.05f), IronFaunaPalette.SteelDark);

                if (open)
                {
                    // Recessed lit locker interior with stocked armor shelves!
                    Box(lkr, "Interior", new Vector3(0f, 1.9f, -0.05f), new Vector3(1.24f, 3.5f, 0.14f), IronFaunaPalette.SteelBlack);
                    Box(lkr, "StripLight", new Vector3(0f, 3.55f, -0.10f), new Vector3(1.08f, 0.08f, 0.08f), IronFaunaPalette.CyanEnergy, true);
                    // Open locker door swung outward
                    Box(lkr, "OpenDoor", new Vector3(0.76f, 1.9f, -0.55f), new Vector3(0.08f, 3.55f, 0.95f), IronFaunaPalette.SteelBare);
                    // Shelves with colorful stowed armor parts (Common, Rare, Epic, Legendary glow)
                    Color[] partCols = { IronFaunaPalette.RarityRare, IronFaunaPalette.RarityEpic, IronFaunaPalette.RarityLegendary };
                    for (int s = 0; s < 3; s++)
                    {
                        float sy = 0.85f + s * 0.95f;
                        Box(lkr, "Shelf_" + s, new Vector3(0f, sy, -0.14f), new Vector3(1.20f, 0.07f, 0.65f), IronFaunaPalette.DarkIron);
                        Box(lkr, "StoredPart_" + s, new Vector3(-0.22f + s * 0.20f, sy + 0.28f, -0.18f), new Vector3(0.46f, 0.42f, 0.42f), partCols[(i + s) % partCols.Length]);
                        Box(lkr, "PartCore_" + s, new Vector3(-0.22f + s * 0.20f, sy + 0.28f, -0.40f), new Vector3(0.16f, 0.12f, 0.06f), partCols[(i + s) % partCols.Length], true);
                    }
                }
                else
                {
                    // Closed heavy locker door with vents & handle
                    Box(lkr, "Door", new Vector3(0f, 1.9f, -0.12f), new Vector3(1.30f, 3.6f, 0.08f), i % 2 == 0 ? IronFaunaPalette.SteelCast : IronFaunaPalette.DarkIron);
                    Box(lkr, "Handle", new Vector3(0.48f, 1.9f, -0.20f), new Vector3(0.08f, 0.34f, 0.08f), IronFaunaPalette.HazardYellow);
                }
            }

            // Steel workbench & crate in front
            Box(root, "ToolBench", new Vector3(2.8f, 0.55f, -0.4f), new Vector3(2.2f, 1.1f, 1.0f), IronFaunaPalette.DarkIron);
            Box(root, "BenchTop", new Vector3(2.8f, 1.14f, -0.4f), new Vector3(2.35f, 0.10f, 1.12f), IronFaunaPalette.SteelBare);

            // Clean industrial shop lights
            var key = new GameObject("LockerSpot").AddComponent<Light>();
            key.transform.SetParent(root, false);
            key.transform.localPosition = new Vector3(1.8f, 6.2f, -2.6f);
            key.transform.localRotation = Quaternion.LookRotation((new Vector3(1.2f, 1.8f, 2.0f) - key.transform.localPosition).normalized, Vector3.up);
            key.type = LightType.Spot;
            key.color = IronFaunaPalette.StudioKey;
            key.spotAngle = 64f;
            key.range = 20f;
            key.intensity = 46f;

            var fill = new GameObject("LockerFill").AddComponent<Light>();
            fill.transform.SetParent(root, false);
            fill.transform.localPosition = new Vector3(1.4f, 3.2f, 0.2f);
            fill.type = LightType.Point;
            fill.color = IronFaunaPalette.CyanEnergy;
            fill.range = 12f;
            fill.intensity = 8f;
        }

        private void BuildBackAlley()
        {
            _alleyRoot = new GameObject("OutsideBackAlley");
            _alleyRoot.transform.SetParent(transform, false);
            _alleyRoot.transform.position = AlleyOrigin;
            var root = _alleyRoot.transform;

            // Wet dark alleyway asphalt
            var asphalt = Box(root, "AlleyAsphalt", new Vector3(0f, -0.25f, 0f), new Vector3(18f, 0.5f, 32f), IronFaunaPalette.CityAsphalt);
            asphalt.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.CityAsphalt);

            // Tall exterior arena building walls forming a tight gritty alley corridor!
            var leftWall = Box(root, "ArenaExteriorLeft", new Vector3(-4.6f, 6.0f, 0f), new Vector3(0.8f, 12f, 28f), IronFaunaPalette.PitWall);
            leftWall.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.PitWall);
            var rightWall = Box(root, "AlleyBrickRight", new Vector3(5.6f, 6.0f, 0f), new Vector3(0.8f, 12f, 28f), IronFaunaPalette.FoundryRust);
            rightWall.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.FoundryRust);

            // Back chain-link fence & alleyway concrete curb
            Box(root, "AlleyBackWall", new Vector3(0.5f, 2.4f, 9.5f), new Vector3(11f, 4.8f, 0.4f), IronFaunaPalette.DarkIron);
            for (int i = -4; i <= 4; i++)
            {
                Box(root, "FencePost_" + i, new Vector3(i * 1.15f, 3.2f, 6.4f), new Vector3(0.10f, 6.4f, 0.10f), IronFaunaPalette.SteelDark);
            }

            // Neon crimson "BLACK MARKET / CHOP SHOP" wall sign mounted outside the building
            Box(root, "NeonBacker", new Vector3(5.15f, 4.4f, 1.8f), new Vector3(0.14f, 1.1f, 3.2f), IronFaunaPalette.SteelBlack);
            Box(root, "NeonBarTop", new Vector3(5.05f, 4.82f, 1.8f), new Vector3(0.08f, 0.10f, 2.9f), IronFaunaPalette.ContrabandRed, true);
            Box(root, "NeonBarBot", new Vector3(5.05f, 3.98f, 1.8f), new Vector3(0.08f, 0.10f, 2.9f), IronFaunaPalette.ContrabandRed, true);

            // Rusted alley dumpster & stacked crates
            Box(root, "Dumpster", new Vector3(-2.6f, 0.9f, 2.4f), new Vector3(2.4f, 1.8f, 3.2f), IronFaunaPalette.JungleRear);
            Box(root, "DumpsterLid", new Vector3(-2.6f, 1.88f, 2.4f), new Vector3(2.55f, 0.16f, 3.35f), IronFaunaPalette.DarkIron);

            // Open Contraband Trunk / Smuggler Crate right in front of the dealer!
            var trunk = new GameObject("ContrabandCrate").transform;
            trunk.SetParent(root, false);
            trunk.localPosition = new Vector3(2.4f, 0f, 0.3f);
            Box(trunk, "CrateBase", new Vector3(0f, 0.45f, 0f), new Vector3(1.85f, 0.90f, 1.15f), IronFaunaPalette.DarkIron);
            Box(trunk, "CrateOpenLid", new Vector3(0f, 1.38f, 0.56f), new Vector3(1.85f, 0.95f, 0.10f), IronFaunaPalette.SteelDark, false, Quaternion.Euler(-22f, 0f, 0f));
            _crateGlow = Box(trunk, "StolenTechCore", new Vector3(0f, 0.94f, 0f), new Vector3(1.45f, 0.14f, 0.78f), IronFaunaPalette.ContrabandRed, true).transform;
            Box(trunk, "StolenGoldPart", new Vector3(-0.35f, 1.06f, 0f), new Vector3(0.45f, 0.24f, 0.40f), IronFaunaPalette.RarityLegendary);
            Box(trunk, "StolenVoidPart", new Vector3(0.38f, 1.08f, 0f), new Vector3(0.42f, 0.28f, 0.38f), IronFaunaPalette.VoidEnergy, true);

            // Shady Back-Alley Dealer NPC ("Rust-Eye" Giddy) standing behind the open crate!
            var dealer = new GameObject("RustEyeDealer").transform;
            dealer.SetParent(root, false);
            dealer.localPosition = new Vector3(2.4f, 0f, 1.65f);
            dealer.localRotation = Quaternion.Euler(0f, 192f, 0f);
            Box(dealer, "Boots", new Vector3(0f, 0.18f, 0f), new Vector3(0.56f, 0.36f, 0.36f), IronFaunaPalette.CoachBoots);
            Box(dealer, "CoatLegs", new Vector3(0f, 0.72f, 0f), new Vector3(0.62f, 0.78f, 0.44f), IronFaunaPalette.SteelBlack);
            Box(dealer, "TrenchCoat", new Vector3(0f, 1.48f, 0f), new Vector3(0.76f, 0.84f, 0.46f), IronFaunaPalette.DarkIron);
            Box(dealer, "Collar", new Vector3(0f, 1.92f, -0.04f), new Vector3(0.52f, 0.22f, 0.42f), IronFaunaPalette.PitRust);
            var head = Box(dealer, "DealerHead", new Vector3(0f, 2.18f, 0f), new Vector3(0.36f, 0.38f, 0.36f), IronFaunaPalette.CoachSkinDark);
            _dealerHead = head.transform;
            Box(head.transform, "CyberEye", new Vector3(0.09f, 0.04f, 0.19f), new Vector3(0.11f, 0.08f, 0.05f), IronFaunaPalette.ContrabandRed, true);
            Box(head.transform, "HoodCap", new Vector3(0f, 0.18f, -0.02f), new Vector3(0.42f, 0.16f, 0.44f), IronFaunaPalette.SteelBlack);

            // Overhead streetlamp arm mounted on right alley wall
            Box(root, "StreetLampArm", new Vector3(4.2f, 6.2f, 0.6f), new Vector3(2.8f, 0.16f, 0.16f), IronFaunaPalette.SteelDark);
            Box(root, "StreetLampBulb", new Vector3(2.85f, 6.02f, 0.6f), new Vector3(0.45f, 0.14f, 0.45f), IronFaunaPalette.PitAmberLamp, true);

            _alleyFlickerLight = new GameObject("AlleyStreetLight").AddComponent<Light>();
            _alleyFlickerLight.transform.SetParent(root, false);
            _alleyFlickerLight.transform.localPosition = new Vector3(2.85f, 5.85f, 0.6f);
            _alleyFlickerLight.transform.localRotation = Quaternion.LookRotation((new Vector3(2.3f, 0.6f, 0.6f) - _alleyFlickerLight.transform.localPosition).normalized, Vector3.up);
            _alleyFlickerLight.type = LightType.Spot;
            _alleyFlickerLight.color = IronFaunaPalette.PitAmberLamp;
            _alleyFlickerLight.spotAngle = 62f;
            _alleyFlickerLight.range = 18f;
            _alleyFlickerLight.intensity = 42f;
            _alleyFlickerLight.shadows = LightShadows.Soft;

            var neonGlow = new GameObject("NeonAlleyGlow").AddComponent<Light>();
            neonGlow.transform.SetParent(root, false);
            neonGlow.transform.localPosition = new Vector3(4.2f, 4.0f, 1.8f);
            neonGlow.type = LightType.Point;
            neonGlow.color = IronFaunaPalette.ContrabandRed;
            neonGlow.range = 12f;
            neonGlow.intensity = 14f;
        }

        private void BuildTradeDesk()
        {
            _tradeRoot = new GameObject("IronNetTradeDesk");
            _tradeRoot.transform.SetParent(transform, false);
            _tradeRoot.transform.position = TradeOrigin;
            var root = _tradeRoot.transform;

            // Pit comms office floor & dark server-room wall
            var floor = Box(root, "OfficeFloor", new Vector3(0f, -0.25f, 0f), new Vector3(20f, 0.5f, 20f), IronFaunaPalette.StudioFloor);
            floor.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.StudioFloor);
            var backWall = Box(root, "OfficeWall", new Vector3(0f, 3.5f, 3.2f), new Vector3(18f, 7f, 0.5f), IronFaunaPalette.PitWall);
            backWall.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.PitWall);

            // Server rack + internet uplink cables on back wall
            Box(root, "ServerRack", new Vector3(2.8f, 1.7f, 2.5f), new Vector3(1.1f, 3.4f, 0.9f), IronFaunaPalette.DarkIron);
            for (int i = 0; i < 6; i++)
            {
                Color led = i % 2 == 0 ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.PartyReady;
                Box(root, "ServerLed_" + i, new Vector3(2.55f + (i % 3) * 0.22f, 0.8f + i * 0.40f, 2.02f), new Vector3(0.08f, 0.05f, 0.04f), led, true);
            }

            // Heavy steel pit-office computer desk positioned at (1.1, 0, 0.8) so it sits cleanly on the right side
            var desk = new GameObject("ComputerDesk").transform;
            desk.SetParent(root, false);
            desk.localPosition = new Vector3(1.15f, 0f, 0.95f);
            Box(desk, "DeskTop", new Vector3(0f, 0.82f, 0f), new Vector3(2.50f, 0.10f, 1.05f), IronFaunaPalette.GunmetalFrame);
            Box(desk, "DeskLegL", new Vector3(-1.12f, 0.40f, 0f), new Vector3(0.14f, 0.80f, 0.92f), IronFaunaPalette.DarkIron);
            Box(desk, "DeskLegR", new Vector3(1.12f, 0.40f, 0f), new Vector3(0.14f, 0.80f, 0.92f), IronFaunaPalette.DarkIron);
            Box(desk, "DeskTowerPC", new Vector3(0.92f, 0.36f, 0.05f), new Vector3(0.34f, 0.68f, 0.64f), IronFaunaPalette.SteelBlack);
            Box(desk, "TowerStrip", new Vector3(0.92f, 0.42f, -0.28f), new Vector3(0.05f, 0.44f, 0.03f), IronFaunaPalette.CyanEnergy, true);

            // Triple curved IronNet trading monitors with live glowing market bars!
            void AddMonitor(string name, Vector3 pos, float yawDeg, float w, Color accent)
            {
                var m = new GameObject(name).transform;
                m.SetParent(desk, false);
                m.localPosition = pos;
                m.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
                Box(m, "Stand", new Vector3(0f, 0.12f, 0.05f), new Vector3(0.12f, 0.24f, 0.12f), IronFaunaPalette.SteelDark);
                Box(m, "Frame", new Vector3(0f, 0.44f, 0f), new Vector3(w, 0.50f, 0.06f), IronFaunaPalette.SteelBlack);
                Box(m, "ScreenBg", new Vector3(0f, 0.44f, -0.035f), new Vector3(w - 0.08f, 0.42f, 0.01f), IronFaunaPalette.UiPanel);
                // Market ticker header + glowing data bars on screen
                Box(m, "Header", new Vector3(0f, 0.59f, -0.044f), new Vector3(w - 0.14f, 0.06f, 0.01f), accent, true);
                for (int r = 0; r < 3; r++)
                {
                    Box(m, "Row_" + r, new Vector3(-0.04f, 0.47f - r * 0.10f, -0.044f), new Vector3(w - 0.22f - r * 0.06f, 0.05f, 0.01f),
                        r == 0 ? IronFaunaPalette.CoachTablet : (r == 1 ? IronFaunaPalette.ScrapGold : IronFaunaPalette.PartyReady), true);
                }
            }
            AddMonitor("MainMonitor",  new Vector3(0.00f, 0.87f, 0.22f), 0f,   0.92f, IronFaunaPalette.CyanEnergy);
            AddMonitor("LeftMonitor",  new Vector3(-0.82f, 0.87f, 0.04f), -26f, 0.72f, IronFaunaPalette.RarityLegendary);
            AddMonitor("RightMonitor", new Vector3(0.82f, 0.87f, 0.04f),  26f, 0.72f, IronFaunaPalette.PartyReady);

            // Animated internet data pulse bar on main monitor
            _screenPulse = Box(desk, "NetPulse", new Vector3(0f, 1.38f, 0.17f), new Vector3(0.68f, 0.03f, 0.02f), IronFaunaPalette.CyanEnergy, true).transform;

            // Illuminated keyboard, mouse, coffee mug & WiFi/Satellite Uplink Router
            Box(desk, "Keyboard", new Vector3(-0.05f, 0.88f, -0.22f), new Vector3(0.56f, 0.03f, 0.20f), IronFaunaPalette.DarkIron);
            Box(desk, "KeyGlow", new Vector3(-0.05f, 0.898f, -0.22f), new Vector3(0.50f, 0.01f, 0.15f), IronFaunaPalette.CyanEnergy, true);
            Box(desk, "Mouse", new Vector3(0.36f, 0.88f, -0.22f), new Vector3(0.09f, 0.035f, 0.14f), IronFaunaPalette.SteelBare);
            Box(desk, "RouterBody", new Vector3(-1.02f, 0.91f, -0.24f), new Vector3(0.28f, 0.08f, 0.20f), IronFaunaPalette.SteelBlack);
            Box(desk, "RouterAnt1", new Vector3(-1.10f, 1.12f, -0.24f), new Vector3(0.025f, 0.36f, 0.025f), IronFaunaPalette.SteelBare);
            Box(desk, "RouterAnt2", new Vector3(-0.94f, 1.12f, -0.24f), new Vector3(0.025f, 0.36f, 0.025f), IronFaunaPalette.SteelBare);
            _routerBeacon = Box(desk, "RouterBeacon", new Vector3(-1.02f, 1.32f, -0.24f), new Vector3(0.09f, 0.09f, 0.09f), IronFaunaPalette.CyanEnergy, true).transform;
            Box(desk, "CoffeeMug", new Vector3(0.60f, 0.94f, -0.28f), new Vector3(0.11f, 0.14f, 0.11f), IronFaunaPalette.HazardYellow);

            // Rolling office chair behind the desk (Coach sits facing the monitors!)
            var chair = new GameObject("OfficeChair").transform;
            chair.SetParent(root, false);
            chair.localPosition = new Vector3(1.12f, 0f, 0.10f);
            Box(chair, "ChairBase", new Vector3(0f, 0.08f, 0f), new Vector3(0.62f, 0.08f, 0.62f), IronFaunaPalette.SteelBlack);
            Box(chair, "ChairPost", new Vector3(0f, 0.28f, 0f), new Vector3(0.09f, 0.36f, 0.09f), IronFaunaPalette.SteelBare);
            Box(chair, "ChairSeat", new Vector3(0f, 0.48f, 0f), new Vector3(0.54f, 0.08f, 0.50f), IronFaunaPalette.DarkIron);
            Box(chair, "ChairBack", new Vector3(0f, 0.88f, -0.23f), new Vector3(0.50f, 0.72f, 0.08f), IronFaunaPalette.DarkIron);
            Box(chair, "ChairTrim", new Vector3(0f, 0.88f, -0.275f), new Vector3(0.42f, 0.06f, 0.02f), IronFaunaPalette.CyanEnergy, true);

            // YOUR customized Coach sitting in the chair typing on the computer!
            var p = PilotStore.GaragePilot;
            _tradeCoach = RingsideCoach.Create(root, new Vector3(1.12f, 0f, 0.14f), 0f,
                p != null ? p.coachSuit : 0, p != null ? p.coachSkin : 0, IronFaunaPalette.CornerBlue,
                p != null ? p.coachHat : 0, p != null ? p.coachEyewear : 0, p != null ? p.coachGear : 0, p != null ? p.coachAccent : 0,
                withPlate: false);
            _tradeCoach.SetBaseMood(RingsideCoach.Mood.Computer);

            // Lighting: glowing cyan screen bounce + warm overhead desk lamp
            var screenGlow = new GameObject("MonitorGlow").AddComponent<Light>();
            screenGlow.transform.SetParent(root, false);
            screenGlow.transform.localPosition = new Vector3(1.15f, 1.45f, 0.65f);
            screenGlow.type = LightType.Point;
            screenGlow.color = IronFaunaPalette.CyanEnergy;
            screenGlow.range = 8f;
            screenGlow.intensity = 10f;

            var deskSpot = new GameObject("OfficeSpot").AddComponent<Light>();
            deskSpot.transform.SetParent(root, false);
            deskSpot.transform.localPosition = new Vector3(0.2f, 4.8f, -2.4f);
            deskSpot.transform.localRotation = Quaternion.LookRotation((new Vector3(1.1f, 1.2f, 0.6f) - deskSpot.transform.localPosition).normalized, Vector3.up);
            deskSpot.type = LightType.Spot;
            deskSpot.color = IronFaunaPalette.StudioKey;
            deskSpot.spotAngle = 62f;
            deskSpot.range = 18f;
            deskSpot.intensity = 42f;
        }

        private void BuildCoachStudio()
        {
            _coachRoot = new GameObject("CoachCustomizationStudio");
            _coachRoot.transform.SetParent(transform, false);
            _coachRoot.transform.position = CoachOrigin;
            var root = _coachRoot.transform;

            var floor = Box(root, "StudioFloor", new Vector3(0f, -0.25f, 0f), new Vector3(20f, 0.5f, 20f), IronFaunaPalette.StudioFloor);
            floor.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.StudioFloor);
            var backWall = Box(root, "StudioWall", new Vector3(0f, 3.8f, 3.2f), new Vector3(18f, 7.6f, 0.5f), IronFaunaPalette.PitWall);
            backWall.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.PitWall);
            Box(root, "StudioStripe", new Vector3(0f, 1.2f, 2.92f), new Vector3(18f, 0.16f, 0.04f), IronFaunaPalette.HazardYellow);

            // Illuminated circular podium turntable on the right side for your live 3D Coach!
            _studioTurntable = new GameObject("CoachTurntable").transform;
            _studioTurntable.SetParent(root, false);
            _studioTurntable.localPosition = new Vector3(0.95f, 0f, 0.5f);
            ClamshellParts.Spawn(_studioTurntable, "PodiumBase", ClamshellMeshFactory.Prism(1.15f, 0.16f, 24),
                new Vector3(0f, 0.08f, 0f), Quaternion.identity, IronFaunaPalette.GunmetalFrame, false, true);
            ClamshellParts.Spawn(_studioTurntable, "PodiumRing", ClamshellMeshFactory.Prism(1.22f, 0.05f, 24),
                new Vector3(0f, 0.03f, 0f), Quaternion.identity, IronFaunaPalette.HazardYellow, true, true);

            var p = PilotStore.GaragePilot;
            _studioCoach = RingsideCoach.Create(_studioTurntable, new Vector3(0f, 0.16f, 0f), 180f,
                p != null ? p.coachSuit : 0, p != null ? p.coachSkin : 0, IronFaunaPalette.CornerBlue,
                p != null ? p.coachHat : 0, p != null ? p.coachEyewear : 0, p != null ? p.coachGear : 0, p != null ? p.coachAccent : 0,
                withPlate: false);
            _studioCoach.SetBaseMood(RingsideCoach.Mood.Showcase);

            // Crisp hero portrait lighting for Coach customization
            var key = new GameObject("CoachKey").AddComponent<Light>();
            key.transform.SetParent(root, false);
            key.transform.localPosition = new Vector3(2.1f, 3.4f, -2.5f);
            key.transform.localRotation = Quaternion.LookRotation((new Vector3(0.95f, 1.1f, 0.5f) - key.transform.localPosition).normalized, Vector3.up);
            key.type = LightType.Spot;
            key.color = IronFaunaPalette.StudioKey;
            key.spotAngle = 48f;
            key.range = 16f;
            key.intensity = 44f;

            var rim = new GameObject("CoachRim").AddComponent<Light>();
            rim.transform.SetParent(root, false);
            rim.transform.localPosition = new Vector3(-0.6f, 2.6f, 2.2f);
            rim.type = LightType.Point;
            rim.color = IronFaunaPalette.CyanEnergy;
            rim.range = 10f;
            rim.intensity = 10f;
        }

        public void EnterView(Mode mode, Camera cam)
        {
            _mode = mode;
            _cam = cam;
            gameObject.SetActive(mode != Mode.None);
            if (_lockerRoot != null) _lockerRoot.SetActive(mode == Mode.LockerRoom);
            if (_alleyRoot != null) _alleyRoot.SetActive(mode == Mode.BackAlley);
            if (_tradeRoot != null) _tradeRoot.SetActive(mode == Mode.TradeDesk);
            if (_coachRoot != null) _coachRoot.SetActive(mode == Mode.CoachStudio);

            if (mode == Mode.TradeDesk || mode == Mode.CoachStudio)
            {
                SyncCoachAppearance(PilotStore.GaragePilot);
            }

            if (mode == Mode.LockerRoom || mode == Mode.CoachStudio)
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = IronFaunaPalette.StudioBackdrop;
                RenderSettings.fogStartDistance = 10f;
                RenderSettings.fogEndDistance = 28f;
                RenderSettings.ambientSkyColor = IronFaunaPalette.StudioFill;
                RenderSettings.ambientEquatorColor = IronFaunaPalette.StudioAmbientLow;
                if (_cam != null) { _cam.backgroundColor = IronFaunaPalette.StudioBackdrop; _cam.fieldOfView = mode == Mode.CoachStudio ? 32f : 34f; }
            }
            else if (mode == Mode.TradeDesk)
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = IronFaunaPalette.StudioBackdrop;
                RenderSettings.fogStartDistance = 8f;
                RenderSettings.fogEndDistance = 24f;
                RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.StudioBackdrop, IronFaunaPalette.CyanEnergy, 0.22f);
                RenderSettings.ambientEquatorColor = IronFaunaPalette.StudioAmbientLow;
                if (_cam != null) { _cam.backgroundColor = IronFaunaPalette.StudioBackdrop; _cam.fieldOfView = 35f; }
            }
            else if (mode == Mode.BackAlley)
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = IronFaunaPalette.CitySkyZenith;
                RenderSettings.fogStartDistance = 6f;
                RenderSettings.fogEndDistance = 24f;
                RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.CitySkyZenith, IronFaunaPalette.CitySkyHorizon, 0.35f);
                RenderSettings.ambientEquatorColor = IronFaunaPalette.CitySkyZenith;
                if (_cam != null) { _cam.backgroundColor = IronFaunaPalette.CitySkyZenith; _cam.fieldOfView = 34f; }
            }
            ApplyCamera(0f);
        }

        public void ExitView()
        {
            _mode = Mode.None;
            if (_lockerRoot != null) _lockerRoot.SetActive(false);
            if (_alleyRoot != null) _alleyRoot.SetActive(false);
            if (_tradeRoot != null) _tradeRoot.SetActive(false);
            if (_coachRoot != null) _coachRoot.SetActive(false);
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_mode == Mode.None) return;
            float t = Time.unscaledTime;
            if (_mode == Mode.BackAlley)
            {
                if (_alleyFlickerLight != null)
                {
                    float n = Mathf.PerlinNoise(t * 9f, 2.1f);
                    _alleyFlickerLight.intensity = n < 0.16f ? 8f : 38f + n * 10f;
                }
                if (_dealerHead != null) _dealerHead.localRotation = Quaternion.Euler(4f, Mathf.Sin(t * 0.7f) * 14f, 0f);
                if (_crateGlow != null) _crateGlow.localScale = new Vector3(1.45f, 0.12f + Mathf.Sin(t * 3.5f) * 0.03f, 0.78f);
            }
            else if (_mode == Mode.TradeDesk)
            {
                if (_routerBeacon != null)
                {
                    float pulse = 0.75f + 0.35f * Mathf.Sin(t * 6.5f);
                    _routerBeacon.localScale = new Vector3(0.09f, 0.09f, 0.09f) * pulse;
                }
                if (_screenPulse != null)
                {
                    float w = 0.25f + 0.48f * Mathf.Abs(Mathf.Sin(t * 1.9f));
                    _screenPulse.localScale = new Vector3(w, 0.03f, 0.02f);
                }
            }
            else if (_mode == Mode.CoachStudio)
            {
                if (_studioTurntable != null)
                {
                    _studioSpinAngle += Time.unscaledDeltaTime * 22f;
                    _studioTurntable.localRotation = Quaternion.Euler(0f, Mathf.Sin(_studioSpinAngle * Mathf.Deg2Rad) * 42f, 0f);
                }
            }
            ApplyCamera(t);
        }

        private void ApplyCamera(float t)
        {
            if (_cam == null) return;
            if (_mode == Mode.LockerRoom)
            {
                Vector3 focus = LockerOrigin + new Vector3(-0.3f, 1.9f, 2.0f);
                Vector3 pos = LockerOrigin + new Vector3(-0.2f + Mathf.Sin(t * 0.2f) * 0.25f, 2.25f, -5.8f);
                _cam.transform.position = pos;
                _cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
            }
            else if (_mode == Mode.BackAlley)
            {
                Vector3 focus = AlleyOrigin + new Vector3(0.4f, 1.65f, 1.1f);
                Vector3 pos = AlleyOrigin + new Vector3(0.8f + Mathf.Sin(t * 0.25f) * 0.2f, 2.15f, -5.8f);
                _cam.transform.position = pos;
                _cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
            }
            else if (_mode == Mode.TradeDesk)
            {
                // 3/4 side-rear angle showing BOTH your seated Coach typing AND the triple glowing internet monitors on the right half!
                Vector3 focus = TradeOrigin + new Vector3(0.25f, 1.15f, 0.72f);
                Vector3 pos = TradeOrigin + new Vector3(-1.35f + Mathf.Sin(t * 0.25f) * 0.14f, 1.85f, -2.35f);
                _cam.transform.position = pos;
                _cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
            }
            else if (_mode == Mode.CoachStudio)
            {
                // Zoomed-out hero portrait framing so Coach has full headroom below top bar + full boots & turntable!
                Vector3 focus = CoachOrigin + new Vector3(0.24f, 1.06f, 0.50f);
                Vector3 pos = CoachOrigin + new Vector3(0.18f, 1.32f, -4.25f);
                _cam.transform.position = pos;
                _cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
            }
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color col, bool emissive = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(col, emissive, true);
            var c = go.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
            return go;
        }
    }
}
