using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// The fourth chore from the storyboard: the stains on the floor. A scrubbing brush lies by the kitchen;
    /// put (or hold) its bristles on a stain and the stain shrinks and fades away. Moving it back and forth
    /// (scrubbing) cleans twice as fast. No text: the stain itself shows how far along you are.
    /// </summary>
    public class FloorChore : MonoBehaviour
    {
        public static FloorChore Instance { get; private set; }

        private const float ScrubTime = 3f;

        public readonly List<Transform> Stains = new List<Transform>();
        private readonly Dictionary<Transform, float> _progress = new Dictionary<Transform, float>();
        private readonly Dictionary<Transform, Vector3> _startScale = new Dictionary<Transform, Vector3>();
        public Rigidbody Brush { get; private set; }
        private Renderer _brushRenderer;
        private AudioSource _scrubLoop;
        private Vector3 _lastBrushPos;

        /// <summary>VS2 has no floor stains (the OCD morning is about dishes, bed and laundry).</summary>
        public bool Disabled { get; private set; }
        public int Total => Disabled ? 0 : Stains.Count + _cleaned;
        public int Cleaned => _cleaned;
        private int _cleaned;

        private void Awake() => Instance = this;

        private void OnEnable() => MindState.MindChosen += OnChosen;
        private void OnDisable() => MindState.MindChosen -= OnChosen;

        private void OnChosen(Mind m)
        {
            if (m != Mind.OCD) return;
            Disabled = true;
            foreach (var s in Stains) if (s != null) s.gameObject.SetActive(false);
            Stains.Clear();
            if (Brush != null) Brush.gameObject.SetActive(false);
            ChoreBoard.Changed();
        }

        private void Start()
        {
            foreach (var t in FindObjectsByType<Transform>())
                if (t.name == "Stain" && t.GetComponent<Renderer>() != null)
                {
                    Stains.Add(t);
                    _startScale[t] = t.localScale;
                }
            MakeBrush();
            ChoreBoard.Changed();
        }

        /// <summary>
        /// A copy of a piece of laundry becomes the brush (so it is grabbable with the same Building Block setup),
        /// with its mesh and collider swapped for a scrubbing brush: wooden block, grip and blue bristles.
        /// </summary>
        private void MakeBrush()
        {
            var source = FindAnyObjectByType<Garment>(FindObjectsInactive.Include);
            if (source == null) return;
            var go = Instantiate(source.gameObject, Spots.Pos("Rag", new Vector3(-1.0f, 0.04f, 1.72f)) + Vector3.up * 0.03f, Quaternion.Euler(0, 15, 0));
            go.SetActive(true);
            go.name = "[Grab] Scrub Brush";
            DestroyImmediate(go.GetComponent<Garment>());
            go.transform.localScale = Vector3.one;

            var mesh = BuildBrushMesh();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mc = go.GetComponent<MeshCollider>();
            if (mc != null) { mc.sharedMesh = mesh; mc.convex = true; }

            _brushRenderer = go.GetComponent<Renderer>();
            var template = _brushRenderer.sharedMaterial;
            Material M(Color c, float smooth)
            {
                var m = new Material(template) { color = c, mainTexture = null };
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            _brushRenderer.sharedMaterials = new[]
            {
                M(new Color(0.62f, 0.42f, 0.24f), 0.35f), // wood block + grip
                M(new Color(0.16f, 0.42f, 0.78f), 0.1f),  // bristles
            };

            Brush = go.GetComponent<Rigidbody>();
            Brush.isKinematic = false;
            Brush.mass = 0.4f;
            _lastBrushPos = Brush.position;
            _scrubLoop = Sfx.Loop(go, Sfx.Scrub, 0f, 5f);
            _scrubLoop.Play();
        }

        /// <summary>Hand scrubbing brush, origin at the centre of the block, bristles pointing down (-y).</summary>
        private static Mesh BuildBrushMesh()
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var wood = new List<CombineInstance>();
            var bristles = new List<CombineInstance>();
            void Add(List<CombineInstance> list, Vector3 pos, Vector3 size, float rotZ = 0)
                => list.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(pos, Quaternion.Euler(0, 0, rotZ), size) });

            Add(wood, new Vector3(0, 0, 0), new Vector3(0.22f, 0.03f, 0.075f));                // block
            Add(wood, new Vector3(-0.085f, 0.035f, 0), new Vector3(0.018f, 0.045f, 0.03f));      // grip posts
            Add(wood, new Vector3(0.085f, 0.035f, 0), new Vector3(0.018f, 0.045f, 0.03f));
            Add(wood, new Vector3(0, 0.062f, 0), new Vector3(0.19f, 0.016f, 0.032f));           // grip bar
            // bristles: rows of tufts under the block
            for (int x = 0; x < 9; x++)
                for (int z = 0; z < 3; z++)
                    Add(bristles, new Vector3(-0.096f + x * 0.024f, -0.031f, -0.024f + z * 0.024f), new Vector3(0.016f, 0.034f, 0.016f));

            Mesh Combine(List<CombineInstance> list)
            {
                var m = new Mesh();
                m.CombineMeshes(list.ToArray(), true, true);
                return m;
            }
            var mesh = new Mesh { name = "Scrub Brush" };
            mesh.CombineMeshes(new[]
            {
                new CombineInstance { mesh = Combine(wood), transform = Matrix4x4.identity },
                new CombineInstance { mesh = Combine(bristles), transform = Matrix4x4.identity },
            }, false, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Update()
        {
            if (Brush == null || Disabled || !Brush.gameObject.activeInHierarchy) return;
            var b = _brushRenderer.bounds;
            var p = b.center;
            float speed = (Brush.position - _lastBrushPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastBrushPos = Brush.position;
            bool scrubbingAny = false;

            for (int i = Stains.Count - 1; i >= 0; i--)
            {
                var s = Stains[i];
                var d = s.position - p;
                float reach = Mathf.Max(s.lossyScale.x, s.lossyScale.z) * 0.3f + 0.1f;
                bool on = b.min.y - s.position.y < 0.12f && new Vector2(d.x, d.z).magnitude < reach;
                _progress.TryGetValue(s, out var t);
                if (on)
                {
                    t += Time.deltaTime * (speed > 0.15f ? 2f : 1f);
                    scrubbingAny = true;
                }
                _progress[s] = t;

                // the stain itself shows the progress: it shrinks while you scrub
                if (_startScale.TryGetValue(s, out var start))
                {
                    float k = 1f - 0.55f * Mathf.Clamp01(t / ScrubTime);
                    s.localScale = new Vector3(start.x * k, start.y, start.z * k);
                }
                if (t < ScrubTime) continue;

                Stains.RemoveAt(i);
                _progress.Remove(s);
                _cleaned++;
                StartCoroutine(Fade(s));
                MindAudio.PlayAt(MindAudio.Chime, s.position, 0.5f);
                MindInput.Buzz(0.4f, 0.1f, true, true);
                ChoreBoard.Changed();
            }

            if (_scrubLoop != null)
                _scrubLoop.volume = Mathf.MoveTowards(_scrubLoop.volume, scrubbingAny ? (speed > 0.15f ? 0.9f : 0.45f) : 0f, Time.deltaTime * 4f);
            if (scrubbingAny && speed > 0.15f && Time.frameCount % 6 == 0) MindInput.Buzz(0.15f, 0.04f, true, true);
        }

        private static IEnumerator Fade(Transform s)
        {
            var start = s.localScale;
            for (float a = 0; a < 1; a += Time.deltaTime * 2)
            {
                s.localScale = Vector3.Lerp(start, new Vector3(0, start.y, 0), a);
                yield return null;
            }
            s.gameObject.SetActive(false);
        }
    }
}
