using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SaturdayStudio.EditorTools
{
    /// <summary>
    /// A messier Saturday morning for the apartment scene: more dirty dishes all over the flat (they all count for the
    /// dish chore), a basket for the wet laundry in front of the washer, and clutter: takeaway leftovers, cans,
    /// crumpled paper, socks, a pizza box, books and a jacket. Small clutter can be picked up (it makes sounds,
    /// it gets smudged by "dirty" OCD hands); the big pieces stay where they are.
    /// </summary>
    public static class Mess
    {
        private const string MatFolder = "Assets/SaturdayStudio/Materials";

        public static void Add(Transform grabs, Transform props)
        {
            // pillows: lying flat, the sofa one along the seat
            var pillows = Children(grabs, "[Grab] Pillow");
            if (pillows.Count > 0) pillows[0].rotation = Quaternion.Euler(0, 90, 0);
            if (pillows.Count > 1) pillows[1].rotation = Quaternion.Euler(0, 20, 0);

            const float coffee = 0.385f, counter = 0.912f, floor = 0.002f, table = 0.765f;

            // ---------- more dirty dishes (12 plates, 3 bowls, 4 mugs, the pan: they fill the drying rack exactly) ----------
            var plate = Children(grabs, "[Grab] Plate").First();
            var bowl = Children(grabs, "[Grab] Bowl").First();
            var mug = Children(grabs, "[Grab] Mug Blue").First();
            Clone(plate, grabs, new Vector3(0.82f, coffee, -5.62f), 10);
            Clone(plate, grabs, new Vector3(0.82f, coffee + 0.016f, -5.62f), 40);
            Clone(plate, grabs, new Vector3(1.18f, coffee, -4.72f), 0);
            Clone(plate, grabs, new Vector3(2.45f, counter, 0.32f), 0);
            Clone(plate, grabs, new Vector3(2.45f, counter + 0.016f, 0.32f), 25);
            Clone(plate, grabs, new Vector3(1.75f, floor, -5.95f), 0);      // on the floor by the sofa
            Clone(plate, grabs, new Vector3(-2.15f, floor, -6.35f), 0);     // on the bedroom floor
            Clone(bowl, grabs, new Vector3(1.12f, coffee, -5.32f), 0);
            Clone(bowl, grabs, new Vector3(-2.25f, floor, -4.25f), 0);
            Clone(mug, grabs, new Vector3(0.68f, coffee, -4.88f), 70);
            Clone(mug, grabs, new Vector3(1.62f, floor, -3.85f), -20);

            // ---------- the wet laundry goes into this basket, beside the washer, at the end of the counter ----------
            var basket = Children(grabs, "[Grab] Laundry Basket").First();
            var wet = Object.Instantiate(basket.gameObject, grabs);
            wet.name = "[Grab] Wet Laundry Basket";
            wet.transform.SetPositionAndRotation(new Vector3(2.38f, 0.01f, -2.78f), Quaternion.identity);
            wet.GetComponent<MeshRenderer>().sharedMaterial = Mat("WetBasket", new Color(0.55f, 0.72f, 0.86f), 0.3f);
            Drop(wet);

            // ---------- clutter you can pick up ----------
            var template = Children(grabs, "[Grab] Phone").First();
            var cyl = Builtin("Cylinder");
            var sphere = Builtin("Sphere");
            var capsule = Builtin("Capsule");
            var cube = Builtin("Cube");
            var red = Mat("CanRed", new Color(0.78f, 0.12f, 0.12f), 0.75f);
            var silver = Mat("CanSilver", new Color(0.75f, 0.77f, 0.8f), 0.8f);
            var paper = Mat("CrumpledPaper", new Color(0.93f, 0.92f, 0.88f), 0.05f);
            var sock1 = Mat("SockGrey", new Color(0.5f, 0.5f, 0.52f), 0.02f);
            var sock2 = Mat("SockStriped", new Color(0.85f, 0.4f, 0.35f), 0.02f);
            var cup = Mat("TakeawayCup", new Color(0.95f, 0.93f, 0.88f), 0.2f);
            var chips = Mat("ChipsBag", new Color(0.95f, 0.75f, 0.15f), 0.85f);
            var can = new Vector3(0.033f, 0.06f, 0.033f);
            Junk(template, grabs, "Can", cyl, red, new Vector3(1.12f, coffee + 0.06f, -5.75f), Vector3.zero, can, 0.05f);
            Junk(template, grabs, "Can", cyl, silver, new Vector3(0.75f, coffee + 0.06f, -5.25f), Vector3.zero, can, 0.05f);
            Junk(template, grabs, "Can", cyl, red, new Vector3(1.4f, floor + 0.034f, -6.1f), new Vector3(90, 30, 0), can, 0.05f); // tipped over
            Junk(template, grabs, "Can", cyl, silver, new Vector3(2.5f, counter + 0.06f, 0.62f), Vector3.zero, can, 0.05f);
            foreach (var (pos, k) in new[] { (new Vector3(1.3f, floor + 0.03f, -4.3f), 1f), (new Vector3(0.4f, floor + 0.03f, -6.3f), 0.8f), (new Vector3(-1.9f, floor + 0.03f, -5.6f), 1.1f), (new Vector3(1.15f, coffee + 0.03f, -5.12f), 0.9f), (new Vector3(-0.2f, floor + 0.03f, -3.2f), 1f) })
                Junk(template, grabs, "Crumpled Paper", sphere, paper, pos, new Vector3(Random.Range(0, 90), Random.Range(0, 360), 0), new Vector3(0.07f, 0.058f, 0.064f) * k, 0.02f);
            Junk(template, grabs, "Sock", capsule, sock1, new Vector3(0.2f, floor + 0.012f, -4.6f), new Vector3(0, 40, 90), new Vector3(0.045f, 0.1f, 0.025f), 0.03f);
            Junk(template, grabs, "Sock", capsule, sock2, new Vector3(-2.6f, floor + 0.012f, -4.0f), new Vector3(0, -15, 90), new Vector3(0.045f, 0.1f, 0.025f), 0.03f);
            Junk(template, grabs, "Sock", capsule, sock2, new Vector3(1.9f, floor + 0.012f, -3.2f), new Vector3(0, 75, 90), new Vector3(0.045f, 0.1f, 0.025f), 0.03f);
            Junk(template, grabs, "Takeaway Cup", cyl, cup, new Vector3(1.12f, coffee + 0.07f, -5.6f), Vector3.zero, new Vector3(0.08f, 0.07f, 0.08f), 0.05f);
            Junk(template, grabs, "Takeaway Cup", cyl, cup, new Vector3(2.4f, counter + 0.07f, -0.95f), Vector3.zero, new Vector3(0.08f, 0.07f, 0.08f), 0.05f);
            Junk(template, grabs, "Chips Bag", cube, chips, new Vector3(1.55f, floor + 0.02f, -5.1f), new Vector3(0, 30, 0), new Vector3(0.18f, 0.04f, 0.26f), 0.05f);

            // ---------- big clutter that stays put ----------
            var cardboard = Mat("Cardboard", new Color(0.72f, 0.56f, 0.36f), 0.05f);
            var grease = Mat("PizzaGrease", new Color(0.55f, 0.38f, 0.22f), 0.3f);
            var pizza = Static("Pizza Box", cube, cardboard, props, new Vector3(1.0f, coffee + 0.022f, -5.38f), Quaternion.Euler(0, 12, 0), new Vector3(0.34f, 0.04f, 0.34f));
            var lidRot = Quaternion.Euler(0, 12, 0) * Quaternion.Euler(70, 0, 0); // hinged at the back edge, standing up
            var hinge = pizza.transform.TransformPoint(new Vector3(0, 0.5f, -0.5f));
            Static("Pizza Box Lid (open)", cube, cardboard, props, hinge - lidRot * Vector3.forward * 0.17f, lidRot, new Vector3(0.34f, 0.006f, 0.34f), false);
            Static("Grease Stain", cyl, grease, props, pizza.transform.TransformPoint(new Vector3(-0.06f, 0.52f, 0.05f)), Quaternion.Euler(0, 12, 0), new Vector3(0.12f, 0.0006f, 0.09f), false);
            var books = new[] { new Color(0.3f, 0.4f, 0.6f), new Color(0.65f, 0.25f, 0.2f), new Color(0.85f, 0.8f, 0.6f), new Color(0.25f, 0.45f, 0.35f) };
            for (int i = 0; i < books.Length; i++)
                Static("Book", cube, Mat("Book" + i, books[i], 0.2f), props, new Vector3(-0.05f, 0.017f + i * 0.033f, -4.1f), Quaternion.Euler(0, 15 + i * 17, 0), new Vector3(0.17f, 0.032f, 0.24f));
            Static("Book (open, face down)", cube, Mat("Book4", new Color(0.9f, 0.55f, 0.2f), 0.2f), props, new Vector3(2.3f, 0.36f, -4.7f), Quaternion.Euler(0, 70, 6), new Vector3(0.3f, 0.02f, 0.22f));
            var jacket = Mat("Jacket", new Color(0.2f, 0.25f, 0.32f), 0.15f);
            Static("Jacket (on the armchair)", cube, jacket, props, new Vector3(1.75f, 0.52f, -3.2f), Quaternion.Euler(8, 35, -18), new Vector3(0.45f, 0.05f, 0.55f));
            Static("Towel (on a chair)", cube, Mat("Towel", new Color(0.55f, 0.8f, 0.75f), 0.02f), props, new Vector3(0.45f, 0.62f, -2.25f), Quaternion.Euler(0, 30, 75), new Vector3(0.35f, 0.02f, 0.45f));
            Static("Shoe", cube, Mat("Shoe", new Color(0.15f, 0.15f, 0.17f), 0.3f), props, new Vector3(-0.6f, 0.04f, -1.6f), Quaternion.Euler(0, 20, 0), new Vector3(0.1f, 0.08f, 0.27f));
            Static("Shoe", cube, Mat("Shoe", new Color(0.15f, 0.15f, 0.17f), 0.3f), props, new Vector3(-0.35f, 0.04f, -1.95f), Quaternion.Euler(0, -60, 85), new Vector3(0.1f, 0.08f, 0.27f));
            AssetDatabase.SaveAssets();
        }

        private static List<Transform> Children(Transform parent, string name) =>
            parent.Cast<Transform>().Where(t => t.name == name).ToList();

        private static void Clone(Transform source, Transform parent, Vector3 pos, float yaw)
        {
            var go = Object.Instantiate(source.gameObject, parent);
            go.name = source.name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            Drop(go);
        }

        /// <summary>Sets the object down on whatever is below it (table, counter, floor, another plate).</summary>
        private static void Drop(GameObject go)
        {
            Physics.SyncTransforms();
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            var b = r.bounds;
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.4f, b.center.z), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(go.transform)) continue;
                if (h.point.y > b.max.y + 0.05f) continue;
                best = Mathf.Max(best, h.point.y);
            }
            if (best == float.MinValue) return;
            go.transform.position += Vector3.up * (best - b.min.y + 0.002f);
            Physics.SyncTransforms();
        }

        /// <summary>A grabbable clone of the phone (same Meta interaction setup) with another shape and look.</summary>
        private static void Junk(Transform template, Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 euler, Vector3 scale, float mass)
        {
            var go = Object.Instantiate(template.gameObject, parent);
            go.name = "[Grab] " + name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var mc = go.GetComponent<MeshCollider>();
            if (mc != null) { mc.sharedMesh = mesh; mc.convex = true; }
            go.GetComponent<Rigidbody>().mass = mass;
            Drop(go);
        }

        private static GameObject Static(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool drop = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (!name.Contains("Stain")) go.AddComponent<BoxCollider>().size = mesh.bounds.size;
            if (drop) Drop(go);
            return go;
        }

        private static Mesh Builtin(string n) => Resources.GetBuiltinResource<Mesh>(n + ".fbx");

        private static Material Mat(string name, Color c, float smooth)
        {
            string path = $"{MatFolder}/Mess_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
