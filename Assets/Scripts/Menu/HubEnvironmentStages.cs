using UnityEngine;
using IronFauna.Clamshell;
using IronFauna.Core;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated 3D Hub Environments for IronFauna's distinct station screens:
    /// 1. Storage Locker Room (z = -1200): Heavy industrial steel armor lockers, lit part racks,
    ///    and workbench for the INVENTORY screen.
    /// 2. Outside Back Alley (z = -1600): Gritty dark alleyway outside the arena building with
    ///    wet asphalt, brick walls, chain-link fence, rusted dumpsters, flickering alley streetlamp,
    ///    open contraband trunk, and shady dealer "Rust-Eye" Giddy for the BLK MARKET screen.
    /// </summary>
    public sealed class HubEnvironmentStages : MonoBehaviour
    {
        public static readonly Vector3 LockerOrigin = new Vector3(0f, 0f, -1200f);
        public static readonly Vector3 AlleyOrigin  = new Vector3(0f, 0f, -1600f);

        public enum Mode { None, LockerRoom, BackAlley }

        private GameObject _lockerRoot;
        private GameObject _alleyRoot;
        private Light _alleyFlickerLight;
        private Transform _dealerHead;
        private Transform _crateGlow;
        private Camera _cam;
        private Mode _mode = Mode.None;

        public static HubEnvironmentStages Build()
        {
            var go = new GameObject("HubEnvironmentStages");
            var h = go.AddComponent<HubEnvironmentStages>();
            h.BuildLockerRoom();
            h.BuildBackAlley();
            h.ExitView();
            return h;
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

        public void EnterView(Mode mode, Camera cam)
        {
            _mode = mode;
            _cam = cam;
            gameObject.SetActive(mode != Mode.None);
            if (_lockerRoot != null) _lockerRoot.SetActive(mode == Mode.LockerRoom);
            if (_alleyRoot != null) _alleyRoot.SetActive(mode == Mode.BackAlley);

            if (mode == Mode.LockerRoom)
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = IronFaunaPalette.StudioBackdrop;
                RenderSettings.fogStartDistance = 10f;
                RenderSettings.fogEndDistance = 28f;
                RenderSettings.ambientSkyColor = IronFaunaPalette.StudioFill;
                RenderSettings.ambientEquatorColor = IronFaunaPalette.StudioAmbientLow;
                if (_cam != null) { _cam.backgroundColor = IronFaunaPalette.StudioBackdrop; _cam.fieldOfView = 34f; }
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
            ApplyCamera(t);
        }

        private void ApplyCamera(float t)
        {
            if (_cam == null) return;
            if (_mode == Mode.LockerRoom)
            {
                // Frame open lit armor lockers cleanly on the right side while Inventory panel sits on the left
                Vector3 focus = LockerOrigin + new Vector3(-0.3f, 1.9f, 2.0f);
                Vector3 pos = LockerOrigin + new Vector3(-0.2f + Mathf.Sin(t * 0.2f) * 0.25f, 2.25f, -5.8f);
                _cam.transform.position = pos;
                _cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
            }
            else if (_mode == Mode.BackAlley)
            {
                // Frame shady dealer + glowing open contraband crate in the wet back alley on the right side
                Vector3 focus = AlleyOrigin + new Vector3(0.4f, 1.65f, 1.1f);
                Vector3 pos = AlleyOrigin + new Vector3(0.8f + Mathf.Sin(t * 0.25f) * 0.2f, 2.15f, -5.8f);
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
