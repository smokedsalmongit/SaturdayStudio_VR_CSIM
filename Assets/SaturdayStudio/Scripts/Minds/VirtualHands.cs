using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// The hands you see: the textured hand model from VR_3d_ASSETS/HANDs (right hand, mirrored for the left), baked by
    /// Saturday Studio → Hands → Build Hand Assets into Resources/Hands.
    /// VR: each hand follows Meta's tracked wrist (controllers or hand tracking) and Meta's own hand meshes are hidden.
    /// Desktop: both hands sit low in the view.
    /// The skin shows what the OCD mind feels: grime that spreads from the fingertips (Dirt), a wet shine after washing (Wet),
    /// red, raw skin after too much washing (Raw), soap foam (Foam) and shaking hands when anxiety is high (Tremor).
    /// </summary>
    public class VirtualHands : MonoBehaviour
    {
        public static VirtualHands Instance { get; private set; }

        private const float ModelHandLength = 0.074f; // wrist → middle knuckle of the baked mesh

        private static readonly int DetailMask = Shader.PropertyToID("_DetailMask");
        private static readonly int DetailScale = Shader.PropertyToID("_DetailAlbedoMapScale");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        private class Hand
        {
            public bool Right;
            public Transform Root, Visual;
            public readonly List<Transform> Foam = new List<Transform>();
            public Transform Wrist, Middle, Index, Pinky; // Meta joints
            public Transform Anchor;                     // fallback: controller anchor
        }

        private readonly Hand[] _hands = { new Hand { Right = false }, new Hand { Right = true } };
        private readonly List<Renderer> _metaHands = new List<Renderer>();
        private Material _skin;
        private Texture2D[] _masks;
        private bool _ready;
        private float _dirt, _shownDirt, _nextScan;

        /// <summary>0 = clean, 1 = very dirty.</summary>
        public float Dirt { get => _dirt; set => _dirt = Mathf.Clamp01(value); }
        /// <summary>0..1, wet shine (fades by itself).</summary>
        public float Wet { get; set; }
        /// <summary>0..1, red raw skin from washing too often.</summary>
        public float Raw { get; set; }
        /// <summary>0..1, soap foam on the hands.</summary>
        public float Foam { get; set; }
        /// <summary>0..1, how much the hands shake.</summary>
        public float Tremor { get; set; }

        /// <summary>Palm centres (world), for washing and touching. Null when not available.</summary>
        public Vector3? Palm(bool right)
        {
            var h = _hands[right ? 1 : 0];
            if (h.Root == null || !h.Root.gameObject.activeInHierarchy) return null;
            return h.Visual.TransformPoint(new Vector3(0, -0.01f, 0.05f));
        }

        private void Awake() => Instance = this;

        private IEnumerator Start()
        {
            // wait until we know whether this is VR or desktop mode
            yield return new WaitForSeconds(1.3f);
            var baseMat = Resources.Load<Material>("Hands/HandSkin");
            var left = Resources.Load<Mesh>("Hands/HandLeft");
            var right = Resources.Load<Mesh>("Hands/HandRight");
            if (baseMat == null || left == null || right == null)
            {
                Debug.LogWarning("[VirtualHands] hand assets missing: run Saturday Studio → Hands → Build Hand Assets");
                yield break;
            }
            _skin = new Material(baseMat);
            _masks = new Texture2D[4];
            for (int i = 0; i < 4; i++) _masks[i] = Resources.Load<Texture2D>("Hands/DirtMask" + i);
            var foamMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.97f, 0.98f, 1f) };
            foamMat.SetFloat("_Smoothness", 0.85f);

            foreach (var h in _hands)
            {
                h.Root = new GameObject(h.Right ? "Right Hand" : "Left Hand").transform;
                h.Visual = new GameObject("Hand Mesh").transform;
                h.Visual.SetParent(h.Root, false);
                h.Visual.gameObject.AddComponent<MeshFilter>().sharedMesh = h.Right ? right : left;
                var r = h.Visual.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = _skin;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var rng = new System.Random(h.Right ? 5 : 9);
                for (int i = 0; i < 16; i++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(b.GetComponent<Collider>());
                    b.name = "Foam";
                    b.transform.SetParent(h.Visual, false);
                    // around the palm, the back of the hand and between the fingers
                    b.transform.localPosition = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.08f, ((float)rng.NextDouble() - 0.5f) * 0.045f, (float)rng.NextDouble() * 0.12f);
                    b.transform.localScale = Vector3.one * (0.012f + (float)rng.NextDouble() * 0.016f);
                    b.GetComponent<Renderer>().sharedMaterial = foamMat;
                    b.SetActive(false);
                    h.Foam.Add(b.transform);
                }
            }

            if (MindInput.Desktop)
            {
                var cam = MindInput.Head;
                foreach (var h in _hands)
                {
                    h.Root.SetParent(cam, false);
                    h.Root.localPosition = new Vector3(h.Right ? 0.15f : -0.15f, -0.145f, 0.27f);
                    h.Root.localRotation = Quaternion.Euler(16, h.Right ? -12 : 12, h.Right ? -14 : 14); // back of the hand up, fingers forward
                }
            }
            _ready = true;
        }

        // ---------- VR: follow Meta's joints ----------

        private void Scan()
        {
            _metaHands.Clear();
            foreach (var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include))
            {
                var m = r.sharedMaterial;
                if (m != null && m.shader != null && m.shader.name.Contains("OculusHand")) _metaHands.Add(r);
            }
            foreach (var h in _hands)
            {
                string p = h.Right ? "b_r_" : "b_l_";
                h.Wrist = h.Middle = h.Index = h.Pinky = null;
                foreach (var t in FindObjectsByType<Transform>())
                {
                    string n = t.name;
                    if (!n.StartsWith(p) || !t.gameObject.activeInHierarchy) continue;
                    if (n == p + "wrist" && h.Wrist == null) h.Wrist = t;
                }
                if (h.Wrist != null)
                {
                    foreach (var t in h.Wrist.GetComponentsInChildren<Transform>())
                    {
                        if (t.name == p + "middle1") h.Middle = t;
                        else if (t.name == p + "index1") h.Index = t;
                        else if (t.name == p + "pinky1") h.Pinky = t;
                    }
                }
                var anchor = GameObject.Find(h.Right ? "RightHandAnchor" : "LeftHandAnchor");
                h.Anchor = anchor != null ? anchor.transform : null;
            }
        }

        private static Quaternion Frame(Vector3 wrist, Vector3 middle, Vector3 index, Vector3 pinky, bool right)
        {
            var f = (middle - wrist).normalized;
            var lat = Vector3.ProjectOnPlane(index - pinky, f).normalized;
            var up = Vector3.Cross(f, lat) * (right ? -1 : 1); // back of the hand
            return Quaternion.LookRotation(f, up);
        }

        private void FollowMeta(Hand h)
        {
            bool joints = h.Wrist != null && h.Middle != null && h.Index != null && h.Pinky != null && h.Wrist.gameObject.activeInHierarchy;
            if (joints)
            {
                var w = h.Wrist.position;
                float len = Vector3.Distance(w, h.Middle.position);
                bool valid = len > 0.03f && len < 0.2f; // joints exist but are not tracked yet: all at one point
                h.Root.gameObject.SetActive(valid);
                if (!valid) return;
                h.Root.SetPositionAndRotation(w, Frame(w, h.Middle.position, h.Index.position, h.Pinky.position, h.Right));
                h.Root.localScale = Vector3.one * Mathf.Clamp(len / ModelHandLength, 0.8f, 1.6f);
                return;
            }
            if (h.Anchor != null && h.Anchor.gameObject.activeInHierarchy)
            {
                // no joints: hold the controller, back of the hand facing out and up
                h.Root.gameObject.SetActive(true);
                var a = h.Anchor;
                var up = (a.up * 0.55f + a.right * (h.Right ? 0.85f : -0.85f)).normalized;
                h.Root.SetPositionAndRotation(a.position - a.forward * 0.09f + a.up * 0.01f, Quaternion.LookRotation(a.forward, up));
                h.Root.localScale = Vector3.one * 1.15f;
            }
            else h.Root.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            if (!MindInput.Desktop)
            {
                if (Time.time > _nextScan)
                {
                    _nextScan = Time.time + 1.5f; // hands can switch between controllers and hand tracking
                    Scan();
                }
                foreach (var r in _metaHands) if (r != null && r.enabled) r.enabled = false;
                foreach (var h in _hands) FollowMeta(h);
            }

            // skin
            _shownDirt = Mathf.MoveTowards(_shownDirt, _dirt, Time.deltaTime * 1.2f);
            float d = _shownDirt;
            if (d < 0.01f) _skin.SetFloat(DetailScale, 0);
            else
            {
                int level = Mathf.Clamp(Mathf.FloorToInt(d * 4f - 0.0001f), 0, 3);
                if (_masks[level] != null) _skin.SetTexture(DetailMask, _masks[level]);
                _skin.SetFloat(DetailScale, level == 0 ? Mathf.Clamp01(d / 0.25f) : 1f);
            }
            Wet = Mathf.MoveTowards(Wet, 0, Time.deltaTime / 25f);
            _skin.SetFloat(Smoothness, Mathf.Lerp(0.32f, 0.88f, Wet));
            _skin.SetColor(BaseColor, Color.Lerp(Color.white, new Color(1f, 0.66f, 0.6f), Raw));

            // foam and tremor
            float t = Time.time;
            foreach (var h in _hands)
            {
                if (h.Visual == null) continue;
                for (int i = 0; i < h.Foam.Count; i++)
                {
                    bool on = Foam > (i + 0.5f) / h.Foam.Count;
                    var b = h.Foam[i];
                    if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
                    if (on) b.localScale = Vector3.one * (0.014f + 0.006f * Mathf.Sin(t * 7f + i));
                }
                float k = Tremor * 0.004f;
                h.Visual.localPosition = k <= 0 ? Vector3.zero : new Vector3(
                    (Mathf.PerlinNoise(t * 14f, h.Right ? 1 : 3) - 0.5f) * k * 2,
                    (Mathf.PerlinNoise(t * 15f, h.Right ? 5 : 7) - 0.5f) * k * 2,
                    (Mathf.PerlinNoise(t * 13f, h.Right ? 9 : 11) - 0.5f) * k);
            }
        }
    }
}
