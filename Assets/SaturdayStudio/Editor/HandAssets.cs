using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SaturdayStudio.EditorTools
{
    /// <summary>
    /// Turns the rigged hand model (VR_3d_ASSETS/HANDs, imported to Assets/ThirdParty/Hands) into the two hands the
    /// player sees: the detailed hand is baked in its rest pose into a static mesh, and mirrored for the other side.
    /// Each mesh is stored in a "hand frame": wrist at the origin, fingers along +z, back of the hand up (+y),
    /// so the runtime can line it up with Meta's tracked wrist, index and pinky joints.
    /// Also bakes the grime: four dirt masks (fingertips and palm first, then spreading) and a grime colour map,
    /// used through the URP Lit detail inputs, so the dirt sits in the skin instead of floating on top.
    /// Menu: Saturday Studio → Hands → Build Hand Assets.
    /// </summary>
    public static class HandAssets
    {
        private const string Fbx = "Assets/ThirdParty/Hands/RiggedHand.fbx";
        private const string Out = "Assets/SaturdayStudio/Resources/Hands";

        [MenuItem("Saturday Studio/Hands/Build Hand Assets")]
        public static void Build()
        {
            Directory.CreateDirectory(Out);
            SetupTextures();

            var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                // the detailed hand (most vertices) is the one we use
                var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First();
                var all = go.GetComponentsInChildren<Transform>();
                Transform Bone(string n) => all.First(t => t.name == n);
                // which side's bones drive it?
                string side = Vector3.Distance(Bone("hand.L").position, smr.bounds.center) < Vector3.Distance(Bone("hand.R").position, smr.bounds.center) ? "L" : "R";
                Transform B(string n) => Bone(n + "." + side);

                // BakeMesh conventions differ with negative scale: try the candidates, keep the one that lands on the hand bones
                var t = smr.transform;
                var noScale = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                var bakedScaled = new Mesh(); smr.BakeMesh(bakedScaled, true);
                var bakedRaw = new Mesh(); smr.BakeMesh(bakedRaw, false);
                var target = Bone("hand." + side).position;
                Mesh baked = null; Matrix4x4 mtx = default; float best = float.MaxValue;
                foreach (var (mesh, m4) in new[] { (bakedScaled, noScale), (bakedRaw, noScale), (bakedRaw, t.localToWorldMatrix) })
                {
                    var c = mesh.vertices.Aggregate(Vector3.zero, (q, w) => q + m4.MultiplyPoint3x4(w)) / mesh.vertexCount;
                    float dist = Vector3.Distance(c, target);
                    if (dist < best) { best = dist; baked = mesh; mtx = m4; }
                }
                Debug.Log($"[HandAssets] vertex centre {best:0.000} m from the wrist bone");
                var verts = baked.vertices.Select(v => mtx.MultiplyPoint3x4(v)).ToArray();
                var normals = baked.normals.Select(n => mtx.MultiplyVector(n).normalized).ToArray();
                var tris = baked.triangles;
                var uv = baked.uv;

                var wrist = B("hand").position;
                var feat = new Features
                {
                    Wrist = wrist,
                    Middle = B("finger_middle.01").position,
                    Index = B("finger_index.01").position,
                    Pinky = B("finger_pinky.01").position,
                    Tips = new[] { B("finger_index.03").position, B("finger_middle.03").position, B("finger_ring.03").position, B("finger_pinky.03").position },
                    TipEnds = new[] { Bone($"finger_index.03.{side}_end").position, Bone($"finger_middle.03.{side}_end").position, Bone($"finger_ring.03.{side}_end").position, Bone($"finger_pinky.03.{side}_end").position },
                    Thumb = Bone($"thumb.03.{side}_end").position,
                };

                // is this a right or a left hand? Fingers curl towards the palm.
                bool isRight = IsRightHand(feat);
                Debug.Log($"[HandAssets] detailed hand = {smr.name}, bones .{side}, it is a {(isRight ? "RIGHT" : "LEFT")} hand, {verts.Length} vertices");

                var right = MakeHand(isRight ? "HandRight" : "HandLeft", verts, normals, tris, uv, feat, isRight, false);
                var mirrored = MakeHand(isRight ? "HandLeft" : "HandRight", verts, normals, tris, uv, feat, !isRight, true);
                BuildDirt(right);
                BuildMaterial();
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private class Features
        {
            public Vector3 Wrist, Middle, Index, Pinky, Thumb;
            public Vector3[] Tips, TipEnds;

            public Features Mirror()
            {
                Vector3 M(Vector3 v) => new Vector3(-v.x, v.y, v.z);
                return new Features
                {
                    Wrist = M(Wrist), Middle = M(Middle), Index = M(Index), Pinky = M(Pinky), Thumb = M(Thumb),
                    Tips = Tips.Select(M).ToArray(), TipEnds = TipEnds.Select(M).ToArray(),
                };
            }
        }

        /// <summary>The hand frame (same formula as the runtime uses for Meta's joints).</summary>
        public static Quaternion Frame(Vector3 wrist, Vector3 middle, Vector3 index, Vector3 pinky, bool isRight)
        {
            var f = (middle - wrist).normalized;
            var lat = Vector3.ProjectOnPlane(index - pinky, f).normalized;
            var up = Vector3.Cross(f, lat) * (isRight ? -1 : 1); // back of the hand
            return Quaternion.LookRotation(f, up);
        }

        private static bool IsRightHand(Features ft)
        {
            // with the right-hand formula, "up" is the back of the hand only for a right hand:
            // the curled fingertips (and the thumb) then lie below the knuckle plane
            var rot = Frame(ft.Wrist, ft.Middle, ft.Index, ft.Pinky, true);
            var inv = Quaternion.Inverse(rot);
            float curl = 0;
            for (int i = 0; i < ft.TipEnds.Length; i++) curl += (inv * (ft.TipEnds[i] - ft.Wrist)).y;
            curl += (inv * (ft.Thumb - ft.Wrist)).y;
            Debug.Log($"[HandAssets] curl test (negative = palm below with right-hand frame): {curl:0.0000}");
            return curl < 0;
        }

        private static Mesh MakeHand(string name, Vector3[] verts, Vector3[] normals, int[] tris, Vector2[] uv, Features feat, bool isRight, bool mirror)
        {
            if (mirror)
            {
                verts = verts.Select(v => new Vector3(-v.x, v.y, v.z)).ToArray();
                normals = normals.Select(n => new Vector3(-n.x, n.y, n.z)).ToArray();
                tris = (int[])tris.Clone();
                for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                feat = feat.Mirror();
            }
            var rot = Frame(feat.Wrist, feat.Middle, feat.Index, feat.Pinky, isRight);
            var inv = Quaternion.Inverse(rot);
            var v2 = verts.Select(v => inv * (v - feat.Wrist)).ToArray();
            var n2 = normals.Select(n => inv * n).ToArray();

            // make sure the triangles face the way the normals do
            int agree = 0, total = 0;
            for (int i = 0; i < tris.Length; i += 3 * 7)
            {
                var a = v2[tris[i]]; var b = v2[tris[i + 1]]; var c = v2[tris[i + 2]];
                var gn = Vector3.Cross(b - a, c - a);
                if (gn.sqrMagnitude < 1e-14f) continue;
                total++;
                if (Vector3.Dot(gn, n2[tris[i]] + n2[tris[i + 1]] + n2[tris[i + 2]]) > 0) agree++;
            }
            if (agree < total / 2)
            {
                tris = (int[])tris.Clone();
                for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            }

            var m = new Mesh { name = name, indexFormat = v2.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.vertices = v2;
            m.normals = n2;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateTangents();
            m.RecalculateBounds();
            string path = $"{Out}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            float len = (inv * (feat.Middle - feat.Wrist)).magnitude;
            Debug.Log($"[HandAssets] {name}: winding {agree}/{total}, wrist→middle knuckle {len:0.000} m, bounds {m.bounds.center} {m.bounds.size}");
            return m;
        }

        // ---------- dirt ----------

        public const int DirtLevels = 4;
        private const int Size = 512;

        /// <summary>
        /// Rasterises the hand in UV space. Every texel gets a "how likely is dirt here" value from where it is on the hand
        /// (fingertips and palm first, back of the hand last) plus 3D noise on the surface (so blotches cross UV seams),
        /// and each level keeps the texels above a falling threshold.
        /// </summary>
        private static void BuildDirt(Mesh hand)
        {
            var v = hand.vertices;
            var uv = hand.uv;
            var t = hand.triangles;
            var b = hand.bounds;
            float zMin = b.min.z, zMax = b.max.z;
            var score = new float[Size * Size];
            for (int i = 0; i < score.Length; i++) score[i] = -10;

            for (int i = 0; i < t.Length; i += 3)
            {
                int a = t[i], c = t[i + 1], d = t[i + 2];
                Vector2 pa = uv[a] * Size, pc = uv[c] * Size, pd = uv[d] * Size;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pc.x, pd.x))) - 1);
                int x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pc.x, pd.x))) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pc.y, pd.y))) - 1);
                int y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pc.y, pd.y))) + 1);
                float area = (pc.x - pa.x) * (pd.y - pa.y) - (pd.x - pa.x) * (pc.y - pa.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float w1 = ((pc.x - p.x) * (pd.y - p.y) - (pd.x - p.x) * (pc.y - p.y)) / area;
                    float w2 = ((pd.x - p.x) * (pa.y - p.y) - (pa.x - p.x) * (pd.y - p.y)) / area;
                    float w3 = 1 - w1 - w2;
                    const float e = -0.08f; // a little outside the triangle too, against seams
                    if (w1 < e || w2 < e || w3 < e) continue;
                    var pos = v[a] * w1 + v[c] * w2 + v[d] * w3;
                    score[y * Size + x] = Mathf.Max(score[y * Size + x], DirtScore(pos, zMin, zMax));
                }
            }

            // grime colour: brown-grey, uneven, a few darker grains
            var grime = new Texture2D(256, 256, TextureFormat.RGBA32, true) { name = "Grime", wrapMode = TextureWrapMode.Repeat };
            var rng = new System.Random(3);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.23f + 50, y * 0.23f) * 0.4f;
                float grain = rng.NextDouble() < 0.04 ? 0.55f : 1f;
                // the detail map multiplies the skin by 2 × this colour: 0.5 = no change, lower = darker
                var c = Color.Lerp(new Color(0.27f, 0.2f, 0.13f), new Color(0.41f, 0.33f, 0.23f), n) * (grain < 1 ? 0.75f : 1f);
                c.a = 1;
                grime.SetPixel(x, y, c);
            }
            grime.Apply();
            Save(grime, "Grime");

            float[] thresholds = { 0.78f, 0.58f, 0.38f, 0.12f };
            for (int level = 0; level < DirtLevels; level++)
            {
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "DirtMask" + level, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[Size * Size];
                for (int i = 0; i < px.Length; i++)
                {
                    float s = score[i];
                    float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(thresholds[level] - 0.1f, thresholds[level] + 0.1f, s));
                    // smeared, not painted: the dirt is thinner in places
                    int xx = i % Size, yy = i / Size;
                    a *= 0.55f + 0.45f * Mathf.PerlinNoise(xx * 0.045f + 11f, yy * 0.045f + 5f);
                    byte by = (byte)(a * 255);
                    px[i] = new Color32(255, 255, 255, by);
                }
                tex.SetPixels32(px);
                tex.Apply();
                Save(tex, "DirtMask" + level);
            }
        }

        private static float DirtScore(Vector3 p, float zMin, float zMax)
        {
            float along = Mathf.InverseLerp(0.02f, zMax, p.z);               // 0 wrist … 1 fingertips
            float tips = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1f, along));
            float palm = p.y < 0 ? 0.35f : 0f;                                  // palm side (back of the hand is +y)
            float knuckles = Mathf.Exp(-Mathf.Pow((along - 0.48f) / 0.07f, 2)) * 0.15f;
            float wrist = Mathf.InverseLerp(0.2f, 0f, along) * -0.3f;
            // blotchy 3D noise at two scales
            float n1 = Noise3(p * 38f), n2 = Noise3(p * 110f + Vector3.one * 7f);
            return tips * 0.45f + palm + knuckles + wrist + (n1 - 0.5f) * 0.9f + (n2 - 0.5f) * 0.35f + 0.25f;
        }

        private static float Noise3(Vector3 p)
        {
            float xy = Mathf.PerlinNoise(p.x, p.y), yz = Mathf.PerlinNoise(p.y + 31.4f, p.z), xz = Mathf.PerlinNoise(p.x + 17.1f, p.z + 3.3f);
            return (xy + yz + xz) / 3f * 1.35f - 0.18f;
        }

        private static void Save(Texture2D tex, string name)
        {
            string path = $"{Out}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
        }

        private static void SetupTextures()
        {
            var n = (TextureImporter)AssetImporter.GetAtPath("Assets/ThirdParty/Hands/textures/HAND_N.jpg");
            if (n != null && n.textureType != TextureImporterType.NormalMap)
            {
                n.textureType = TextureImporterType.NormalMap;
                n.SaveAndReimport();
            }
            foreach (var p in new[] { "Assets/ThirdParty/Hands/textures/HAND_C.jpg", "Assets/ThirdParty/Hands/textures/HAND_N.jpg" })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti == null || ti.maxTextureSize == 1024) continue;
                ti.maxTextureSize = 1024; // plenty for a hand, lighter on the Quest
                ti.SaveAndReimport();
            }
        }

        private static void BuildMaterial()
        {
            string path = $"{Out}/HandSkin.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Hands/textures/HAND_C.jpg"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Hands/textures/HAND_N.jpg"));
            mat.SetFloat("_BumpScale", 0.6f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.32f);
            mat.SetFloat("_Metallic", 0);
            mat.SetTexture("_DetailMask", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/DirtMask0.asset"));
            mat.SetTexture("_DetailAlbedoMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Grime.asset"));
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(3, 3));
            mat.SetFloat("_DetailAlbedoMapScale", 0.5f);
            // scaled detail: the runtime fades the grime in and out with _DetailAlbedoMapScale (0 = clean skin)
            mat.EnableKeyword("_DETAIL_SCALED");
            mat.DisableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(mat);
        }
    }
}
