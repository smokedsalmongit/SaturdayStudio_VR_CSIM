using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// The fourth chore from the storyboard: the stains on the floor. A floor brush on a long stick stands by the kitchen
    /// (no kneeling: hold the top of the stick and push the head over a stain); the stain shrinks and fades away. Moving it back and forth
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
        private bool _brushWasHeld;

        /// <summary>Length of the stick, from the grip at the top (the object's origin) down to the brush head.</summary>
        private const float StickLength = 1.12f;
        private const float HeadHalf = 0.015f, BristleLength = 0.034f;
        /// <summary>From the origin (top of the stick) down to the tips of the bristles.</summary>
        private const float TotalLength = StickLength + HeadHalf + BristleLength;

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
            // stands upright on its bristles, grip at about hip height, so it can be taken without bending down
            var foot = Spots.Pos("Rag", new Vector3(-1.0f, 0.04f, 1.72f));
            float floorY = foot.y - 0.04f;
            var go = Instantiate(source.gameObject, new Vector3(foot.x, floorY + TotalLength + 0.005f, foot.z), Quaternion.Euler(0, 15, 0));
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
            Brush.mass = 0.6f;
            Brush.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; // stays standing
            Brush.centerOfMass = new Vector3(0, -StickLength, 0); // the heavy head
            var respawn = go.GetComponent<RespawnIfFallen>();
            if (respawn != null) respawn.ResetStart();
            _lastBrushPos = Brush.position;
            _scrubLoop = Sfx.Loop(go, Sfx.Scrub, 0f, 5f);
            _scrubLoop.Play();
        }

        /// <summary>
        /// Floor brush on a long stick. The origin is the grip at the top of the stick; the head is
        /// <see cref="StickLength"/> below it with the bristles pointing down (-y).
        /// </summary>
        private static Mesh BuildBrushMesh()
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"); // 2 units tall, 1 wide
            var wood = new List<CombineInstance>();
            var bristles = new List<CombineInstance>();
            void Add(List<CombineInstance> list, Vector3 pos, Vector3 size, float rotZ = 0)
                => list.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(pos, Quaternion.Euler(0, 0, rotZ), size) });
            void Rod(List<CombineInstance> list, Vector3 pos, float radius, float length)
                => list.Add(new CombineInstance { mesh = cyl, transform = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(radius * 2, length / 2, radius * 2)) });

            float h = -StickLength;
            Rod(wood, new Vector3(0, -StickLength / 2, 0), 0.0135f, StickLength);           // stick
            Rod(bristles, new Vector3(0, -0.06f, 0), 0.017f, 0.12f);                        // blue rubber grip at the top
            Rod(wood, new Vector3(0, h + 0.04f, 0), 0.02f, 0.05f);                          // socket on the head
            Add(wood, new Vector3(0, h, 0), new Vector3(0.26f, 0.03f, 0.08f));              // head block
            // bristles: rows of tufts under the head
            for (int x = 0; x < 10; x++)
                for (int z = 0; z < 3; z++)
                    Add(bristles, new Vector3(-0.108f + x * 0.024f, h - HeadHalf - BristleLength / 2, -0.026f + z * 0.026f), new Vector3(0.017f, BristleLength, 0.018f));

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
            KeepBrushStanding();
            // the head, not the middle of the stick, does the scrubbing
            var p = Brush.transform.TransformPoint(new Vector3(0, -StickLength, 0));
            float tipY = Brush.transform.TransformPoint(new Vector3(0, -TotalLength, 0)).y;
            float speed = (Brush.position - _lastBrushPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastBrushPos = Brush.position;
            bool scrubbingAny = false;

            for (int i = Stains.Count - 1; i >= 0; i--)
            {
                var s = Stains[i];
                var d = s.position - p;
                float reach = Mathf.Max(s.lossyScale.x, s.lossyScale.z) * 0.3f + 0.1f;
                bool on = Mathf.Min(tipY, p.y) - s.position.y < 0.12f && new Vector2(d.x, d.z).magnitude < reach;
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

        /// <summary>Let go of the brush and it stands back up on its head, so it never has to be picked up from the floor.</summary>
        private void KeepBrushStanding()
        {
            bool held = GrabState.IsHeld(Brush);
            if (held && !_brushWasHeld) Brush.constraints = RigidbodyConstraints.None;
            else if (!held && _brushWasHeld)
            {
                float yaw = Brush.rotation.eulerAngles.y;
                Brush.isKinematic = false;
                Brush.angularVelocity = Vector3.zero;
                // keep the grip where the hand let go, but no lower than standing height
                var top = Brush.position;
                Brush.transform.rotation = Quaternion.Euler(0, yaw, 0);
                var foot = Brush.transform.position - Vector3.up * TotalLength;
                float groundY = float.MinValue, nearest = float.MaxValue;
                foreach (var hit in Physics.RaycastAll(top + Vector3.up * 0.05f, Vector3.down, TotalLength + 2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.rigidbody == Brush || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    groundY = hit.point.y;
                }
                if (foot.y < groundY) Brush.transform.position = new Vector3(top.x, groundY + TotalLength + 0.005f, top.z);
                Brush.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                Physics.SyncTransforms();
            }
            _brushWasHeld = held;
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
