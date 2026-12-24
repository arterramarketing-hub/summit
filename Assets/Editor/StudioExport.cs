using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// Every character as the game shows them (standing, in their own clothes, goggles up), written out for the character
/// studio (Tools/CharacterStudio): STUDIO_OUT/{id}.json and {id}.bin. x is mirrored for the web's right-handed axes.
/// Batch (with graphics): -executeMethod StudioExport.Run
/// </summary>
public static class StudioExport
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 60f;
    static readonly List<CampInput.Touch> none = new List<CampInput.Touch>();
    static RiderBody body; static Camp camp; static MetaUi meta; static ClosetStage stage;
    static string dir;

    public static void Run()
    {
        dir = System.Environment.GetEnvironmentVariable("STUDIO_OUT");
        if (string.IsNullOrEmpty(dir)) dir = "Tools/CharacterStudio/data";
        Directory.CreateDirectory(dir);
        TestPrefs.Pin(); int code = 0;
        try
        {
            SummitImport.EnsureSky(); SummitImport.EnsureBackdrop(); QualitySettings.SetQualityLevel(0, true);
            EditorSceneManager.OpenScene("Assets/Summit/Summit.unity");
            var game = Object.FindFirstObjectByType<SummitGame>();
            TestBoot.Boot(game, false);
            body = game.body; camp = game.camp; meta = game.meta; stage = meta.Stage;
            ChaseCamera.TestDt = Dt;
            var rt = new RenderTexture(590, 1278, 24); Camera.main.targetTexture = rt; meta.UseCamera(Camera.main);
            Settle(20);
            Progress.Grant(200000); meta.ShowShop(1); Settle(30);
            string[] ids = { "rider", "riderf", "val", "breanna", "paul", "nicholas" };
            for (int r = 0; r < ids.Length; r++)
            {
                meta.ClosetTry(Wardrobe.Cat.Rider, r); Settle(12); meta.ClosetBuy(); Settle(10);
                meta.ClosetTry(Wardrobe.Cat.Outfit, Wardrobe.OwnOutfit(r)); Settle(12); meta.ClosetBuy(); Settle(10);
                stage.ShowRide(RideKind.Snowboard, false); stage.Yaw = 0f; Settle(5);
                Write(ids[r], (Transform)typeof(ClosetStage).GetField("spin", NP).GetValue(stage));
            }
            // Alyssa sits at the fire in the game: here she stands, as the others do
            var a = Alyssa.Create(null, new Vector3(500f, 0f, 501f), new Vector3(500f, 0f, 500f), Vector3.forward);
            var rig = (HeroRig)typeof(Alyssa).GetField("h", NP).GetValue(a);
            var model = (Transform)typeof(Alyssa).GetField("model", NP).GetValue(a);
            rig.Begin(); rig.Want(rig.Id("Stand"), 1f); rig.Snap(); rig.Evaluate(0f);
            model.position += new Vector3(500f, 0f, 500f) - rig.Root.position;
            a.transform.position = Vector3.zero;
            var at = new GameObject("at").transform; at.position = new Vector3(500f, 0f, 500f);
            model.SetParent(at, true);
            Write("alyssa", at);
        }
        catch (System.Exception e) { Debug.LogError("STUDIO exception " + e); code = 1; }
        TestPrefs.Restore(); TestHarness.Exit(code);
    }

    static void Settle(int n)
    {
        for (int i = 0; i < n; i++)
        {
            if (meta.ClosetOpen) meta.ClosetStep(none, Dt); else camp.Walk(Vector2.zero, Dt);
            body.Apply(Dt);
            if (stage != null && stage.Open) stage.Pose(Dt);
            camp.CameraStep(Dt);
            typeof(Camp).GetMethod("LateUpdate", NP).Invoke(camp, null);
        }
    }

    static string N(float f) => f.ToString("0.#####", CultureInfo.InvariantCulture);
    static string C(Color c) => $"[{N(c.r)},{N(c.g)},{N(c.b)},{N(c.a)}]";

    static void Write(string id, Transform root)
    {
        var bones = new List<string>(); var at = new List<Vector3>();
        var bin = new MemoryStream(); var w = new BinaryWriter(bin);
        var meshes = new StringBuilder(); string palette = "null"; int tris = 0;
        Vector3 o = root.position;
        int Bone(Transform t)
        {
            int k = bones.IndexOf(t.name);
            if (k < 0) { k = bones.Count; bones.Add(t.name); at.Add(t.position - o); }
            return k;
        }
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
            foreach (var nm in new[] { "GogglesUp", "MaskDown" })
            { int b = smr.sharedMesh.GetBlendShapeIndex(nm); if (b >= 0) smr.SetBlendShapeWeight(b, 100f); }
            var m = new Mesh(); smr.BakeMesh(m, true);
            var l2w = smr.transform.localToWorldMatrix; var v = m.vertices; var n = m.normals; var uv = m.uv;
            var bw = smr.sharedMesh.boneWeights; var bs = smr.bones; var map = new int[bs.Length];
            for (int i = 0; i < bs.Length; i++) map[i] = Bone(bs[i]);
            long off = bin.Position;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = l2w.MultiplyPoint3x4(v[i]) - o, q = l2w.MultiplyVector(n[i]).normalized;
                w.Write(-p.x); w.Write(p.y); w.Write(p.z); w.Write(-q.x); w.Write(q.y); w.Write(q.z);
                w.Write(uv.Length > i ? uv[i].x : 0f); w.Write(uv.Length > i ? uv[i].y : 0f);
                var b = bw[i];
                w.Write(b.weight0); w.Write(b.weight1); w.Write(b.weight2); w.Write(b.weight3);
                w.Write((byte)map[b.boneIndex0]); w.Write((byte)map[b.boneIndex1]); w.Write((byte)map[b.boneIndex2]); w.Write((byte)map[b.boneIndex3]);
            }
            var subs = new StringBuilder(); long ioff = bin.Position;
            for (int s = 0; s < smr.sharedMesh.subMeshCount; s++)
            {
                var t = smr.sharedMesh.GetTriangles(s); tris += t.Length / 3;
                long so = bin.Position;
                for (int i = 0; i < t.Length; i += 3) { w.Write(t[i]); w.Write(t[i + 2]); w.Write(t[i + 1]); }
                var mat = smr.sharedMaterials[Mathf.Min(s, smr.sharedMaterials.Length - 1)];
                // (the materials are the game's own by now: what the model file calls this piece says what it is)
                string src = SourceName(id, smr.name, s);
                var tex = mat.mainTexture as Texture2D; bool gear = mat.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") || src == "Gear";
                if (gear && palette == "null" && tex != null)
                {
                    var cells = new List<string>(); var px = Readable(tex);
                    for (int c = 0; c < 64; c++) cells.Add(C(px.GetPixel((int)((c % 8 + 0.5f) / 8f * px.width), (int)((c / 8 + 0.5f) / 8f * px.height))));
                    palette = "[" + string.Join(",", cells) + "]";
                }
                if (subs.Length > 0) subs.Append(',');
                subs.Append($"{{\"name\":\"{src}\",\"gear\":{(gear ? "true" : "false")},\"offset\":{so},\"count\":{t.Length},\"color\":{C(mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white)},"
                          + $"\"smooth\":{N(mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0f)},\"fuzz\":{N(mat.HasProperty("_Fuzz") ? mat.GetFloat("_Fuzz") : 0f)},\"tex\":{(tex != null && !gear ? "\"" + tex.name + "\"" : "null")}}}");
            }
            if (meshes.Length > 0) meshes.Append(',');
            meshes.Append($"{{\"name\":\"{smr.name}\",\"verts\":{v.Length},\"offset\":{off},\"subs\":[{subs}]}}");
        }
        var bj = new List<string>();
        for (int i = 0; i < bones.Count; i++) bj.Add($"{{\"name\":\"{bones[i]}\",\"at\":[{N(-at[i].x)},{N(at[i].y)},{N(at[i].z)}]}}");
        File.WriteAllBytes($"{dir}/{id}.bin", bin.ToArray());
        File.WriteAllText($"{dir}/{id}.json", $"{{\"id\":\"{id}\",\"tris\":{tris},\"palette\":{palette},\"bones\":[{string.Join(",", bj)}],\"meshes\":[{meshes}]}}");
        Debug.Log($"STUDIO {id}: {tris} triangles, {bones.Count} bones, {bin.Length} bytes");
    }

    static string SourceName(string id, string mesh, int sub)
    {
        string file = id == "rider" ? "Hero" : id == "riderf" ? "HeroF" : id == "val" ? "Buddy" : id == "breanna" ? "Breanna" : id == "paul" ? "Paul" : id == "nicholas" ? "Nicholas" : "Alyssa";
        foreach (var f in new[] { file, "Hero" })
            foreach (var s in Resources.Load<GameObject>("Rider/" + f).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.name == mesh && sub < s.sharedMaterials.Length && s.sharedMaterials[sub] != null) return s.sharedMaterials[sub].name;
        return "Gear";
    }

    static Texture2D Readable(Texture2D t)
    {
        if (t.isReadable) return t;
        var r = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(t, r); var was = RenderTexture.active; RenderTexture.active = r;
        var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); o.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); o.Apply();
        RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); return o;
    }
}
