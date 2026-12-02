using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using IronFauna.Menu.Lobby;
using IronFauna.Pilots;

public static class Program
{
    public static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        Directory.CreateDirectory("out");
        // outfits: default starter, and a few shop combos
        Export("starter", CoachWardrobe.Default(0, 1, 0));
        Export("street", Outfit(0, 2, 1, "head_snapback", "eyes_aviators", "top_hoodie", "outer_none", "hands_fingerless", "legs_jeans", "feet_sneakers", "gear_chain"));
        Export("neon", Outfit(5, 0, 2, "head_cyberhelm", "eyes_arvisor", "top_techweave", "outer_techarmor", "hands_bare", "legs_track", "feet_hightops", "gear_drone"));
        Export("champ", Outfit(2, 3, 3, "head_laurel", "eyes_none", "top_tee", "outer_robe", "hands_wraps", "legs_shorts", "feet_goldkicks", "gear_belt"));
        Export("foundry", Outfit(3, 1, 4, "head_hardhat", "eyes_goggles", "top_thermal", "outer_harness", "hands_gauntlets", "legs_armor", "feet_combat", "gear_clipboard"));
        Export("syndicate", Outfit(1, 4, 5, "head_beanie", "eyes_oracle", "top_leather", "outer_trench", "hands_work", "legs_cargo", "feet_work", "gear_stopwatch"));
        Export("bomber", Outfit(4, 2, 0, "head_bandana", "eyes_specs", "top_track", "outer_bomber", "hands_bare", "legs_cargo", "feet_work", "gear_headset"));
        Export("vest", Outfit(6, 1, 1, "head_crewcap", "eyes_none", "top_tee", "outer_vest", "hands_work", "legs_cargo", "feet_work", "gear_none"));
        { var m = Outfit(3, 1, 0, "head_none", "eyes_none", "top_track", "outer_none", "hands_wraps", "legs_track", "feet_sneakers", "gear_stopwatch"); m.hairStyle = 2; Export("m_slick", m); }
        { var m = Outfit(0, 3, 2, "head_none", "eyes_aviators", "top_tee", "outer_harness", "hands_work", "legs_cargo", "feet_combat", "gear_none"); m.hairStyle = 1; Export("m_buzz", m); }
        Export("f_starter", Fem(CoachWardrobe.Default(1, 0, 2), 0, 4));
        Export("f_bob", Fem(Outfit(7, 2, 1, "head_none", "eyes_aviators", "top_leather", "outer_none", "hands_fingerless", "legs_jeans", "feet_hightops", "gear_chain"), 1, 2));
        Export("f_long", Fem(Outfit(5, 3, 3, "head_none", "eyes_none", "top_track", "outer_bomber", "hands_bare", "legs_track", "feet_sneakers", "gear_headset"), 2, 0));
        Export("f_neon", Fem(Outfit(5, 1, 1, "head_cyberhelm", "eyes_arvisor", "top_techweave", "outer_techarmor", "hands_bare", "legs_track", "feet_hightops", "gear_drone"), 0, 9));
        Export("f_champ", Fem(Outfit(2, 1, 3, "head_laurel", "top_tee", "outer_robe", "hands_wraps", "legs_shorts", "feet_goldkicks", "gear_belt"), 0, 5));
        Export("f_foundry", Fem(Outfit(3, 0, 4, "head_hardhat", "eyes_goggles", "top_thermal", "outer_harness", "hands_gauntlets", "legs_armor", "feet_combat", "gear_clipboard"), 1, 3));
        Export("f_trench", Fem(Outfit(1, 2, 5, "head_beanie", "eyes_specs", "top_hoodie", "outer_trench", "hands_work", "legs_cargo", "feet_work", "gear_stopwatch"), 2, 6));
    }

    static CoachOutfit Outfit(int suit, int skin, int accent, params string[] ids)
    {
        var o = CoachWardrobe.Default(suit, skin, accent);
        foreach (var id in ids)
        {
            if (id == "head_none_x") { o.items[(int)CoachSlot.Head] = null; continue; }
            var it = CoachWardrobe.Get(id); if (it == null) throw new Exception("no item " + id); o.items[(int)it.slot] = it;
        }
        return o;
    }

    static CoachOutfit Fem(CoachOutfit o, int hairStyle, int hairColor)
    {
        o.body = 1; o.hairStyle = hairStyle;
        o.hair = CoachWardrobe.HairColor(0, hairColor);
        return o;
    }

    static void Export(string name, CoachOutfit o)
    {
        var root = new GameObject("Coach");
        var rig = CoachFigure.Build(root.transform, o);
        // RingsideCoach idle pose + tablet carried upright in the left hand
        rig.spine.localRotation = Quaternion.Euler(2f, 0f, 0f);
        rig.shL.localRotation = Quaternion.Euler(6f, 0f, -9f); rig.shR.localRotation = Quaternion.Euler(6f, 0f, 9f);
        rig.elL.localRotation = Quaternion.Euler(-14f, 0f, 0f); rig.elR.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        rig.thL.localRotation = Quaternion.Euler(-2f, 0f, 0f); rig.thR.localRotation = Quaternion.Euler(-2f, 0f, 0f);
        rig.knL.localRotation = Quaternion.Euler(4f, 0f, 0f); rig.knR.localRotation = Quaternion.Euler(4f, 0f, 0f);
        rig.tablet.localPosition = new Vector3(-0.034f, -0.335f, 0.02f); rig.tablet.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var obj = new StringBuilder();
        var mtl = new StringBuilder();
        int vbase = 1, idx = 0, tris = 0, rends = 0;
        void Walk(Transform t)
        {
            var mf = t.gameObject.GetComponent<MeshFilter>();
            var mr = t.gameObject.GetComponent<MeshRenderer>();
            if (mf != null && mr != null && mf.sharedMesh != null)
            {
                rends++;
                var m = t.localToWorldMatrix;
                var mat = mr.sharedMaterial;
                string mn = "m" + (idx++);
                float metal = mat.floats.TryGetValue("_Metallic", out var mm) ? mm : 0f;
                float smooth = mat.floats.TryGetValue("_Smoothness", out var ss) ? ss : 0.5f;
                bool emis = mat.keywords.Contains("_EMISSION");
                mtl.AppendLine($"newmtl {mn}\nKd {mat.color.r} {mat.color.g} {mat.color.b}\nNs {smooth}\nKs {metal}\nKe {(emis ? 1 : 0)}\n# {mat.name}");
                obj.AppendLine($"o {t.parent?.name}_{mat.name}\nusemtl {mn}");
                var v = mf.sharedMesh.vertices; var n = mf.sharedMesh.normals; var tr = mf.sharedMesh.triangles;
                foreach (var p in v) { var w = m.MultiplyPoint3x4(p); obj.AppendLine($"v {w.x:0.#####} {w.y:0.#####} {w.z:0.#####}"); }
                foreach (var q in n) { var w = m.MultiplyVector(q).normalized; obj.AppendLine($"vn {w.x:0.####} {w.y:0.####} {w.z:0.####}"); }
                for (int i = 0; i < tr.Length; i += 3)
                {
                    int a = tr[i] + vbase, b = tr[i + 1] + vbase, c = tr[i + 2] + vbase;
                    obj.AppendLine($"f {a}//{a} {b}//{b} {c}//{c}");
                }
                tris += tr.Length / 3;
                vbase += v.Length;
            }
            foreach (var c in t.children) Walk(c);
        }
        Walk(root.transform);
        obj.Insert(0, $"mtllib {name}.mtl\n");
        File.WriteAllText($"out/{name}.obj", obj.ToString());
        File.WriteAllText($"out/{name}.mtl", mtl.ToString());
        Console.WriteLine($"{name}: {rends} renderers, {vbase - 1} verts, {tris} tris");
        var R = new Renderer3();
        R.Add(root.transform);
        R.Render($"out/{name}_front.raw", new Vector3(0.0f, 1.15f, 3.6f), new Vector3(0f, 0.92f, 0f), 34f, 640, 960);
        R.Render($"out/{name}_34.raw", new Vector3(-2.2f, 1.35f, 2.8f), new Vector3(0f, 0.92f, 0f), 34f, 640, 960);
        R.Render($"out/{name}_back.raw", new Vector3(1.6f, 1.25f, -3.1f), new Vector3(0f, 0.92f, 0f), 34f, 640, 960);
        R.Render($"out/{name}_head.raw", new Vector3(-0.25f, 1.72f, 0.75f), new Vector3(0f, 1.62f, 0f), 30f, 640, 640);
    }
}
