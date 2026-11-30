using System.Collections.Generic;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// The phone's display: dark when idle, a bright pulsing call screen when it rings,
    /// and an endless feed of colourful cards sliding up while you scroll.
    /// </summary>
    public class PhoneScreen : MonoBehaviour
    {
        public enum State { Off, Ringing, Feed }

        public State Mode;

        private Material _glass, _accept;
        private Transform _caller, _ring, _feed;
        private readonly List<Transform> _cards = new List<Transform>();
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private const float W = 0.066f, H = 0.142f;

        public static PhoneScreen On(Rigidbody phone)
        {
            var s = phone.GetComponentInChildren<PhoneScreen>();
            if (s != null) return s;
            var go = new GameObject("Phone Screen");
            go.transform.SetParent(phone.transform, false);
            // the flat top of the phone (+y)
            var b = phone.GetComponent<MeshFilter>() != null ? phone.GetComponent<MeshFilter>().sharedMesh.bounds : new Bounds(Vector3.zero, new Vector3(0.075f, 0.009f, 0.155f));
            go.transform.localPosition = new Vector3(b.center.x, b.max.y + 0.0006f, b.center.z);
            go.transform.localRotation = Quaternion.Euler(90, 0, 0); // quad faces +y
            return go.AddComponent<PhoneScreen>();
        }

        private Material Mat(Color c, float glow)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.EnableKeyword("_EMISSION");
            m.SetColor(Emission, c * glow);
            m.SetFloat("_Smoothness", 0.9f);
            return m;
        }

        private Transform Quad(string n, Transform parent, Vector2 pos, Vector2 size, Material m, float lift)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = n;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(pos.x, pos.y, -lift);
            q.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q.transform;
        }

        private void Start()
        {
            _glass = Mat(new Color(0.02f, 0.03f, 0.05f), 0f);
            Quad("Glass", transform, Vector2.zero, new Vector2(W, H), _glass, 0);

            _caller = new GameObject("Call").transform;
            _caller.SetParent(transform, false);
            Quad("Call Background", _caller, Vector2.zero, new Vector2(W, H), Mat(new Color(0.18f, 0.35f, 0.75f), 1.4f), 0.0002f);
            Quad("Avatar", _caller, new Vector2(0, 0.03f), new Vector2(0.03f, 0.03f), Mat(new Color(1f, 0.8f, 0.55f), 1.6f), 0.0004f);
            _accept = Mat(new Color(0.2f, 0.95f, 0.4f), 2.5f);
            _ring = Quad("Accept", _caller, new Vector2(0, -0.045f), new Vector2(0.022f, 0.022f), _accept, 0.0004f);
            Quad("Decline", _caller, new Vector2(-0.02f, -0.045f), new Vector2(0.012f, 0.012f), Mat(new Color(0.95f, 0.25f, 0.25f), 1.5f), 0.0004f).localPosition += Vector3.left * 0.002f;

            _feed = new GameObject("Feed").transform;
            _feed.SetParent(transform, false);
            Quad("Feed Background", _feed, Vector2.zero, new Vector2(W, H), Mat(new Color(0.95f, 0.95f, 0.97f), 1.0f), 0.0002f);
            Color[] colors = { new Color(1f, 0.45f, 0.5f), new Color(0.45f, 0.7f, 1f), new Color(1f, 0.8f, 0.3f), new Color(0.6f, 0.9f, 0.55f), new Color(0.8f, 0.55f, 1f) };
            for (int i = 0; i < 5; i++)
                _cards.Add(Quad("Card", _feed, new Vector2(0, H / 2 - i * 0.034f), new Vector2(W * 0.86f, 0.028f), Mat(colors[i], 1.6f), 0.0004f));
        }

        private void Update()
        {
            if (_caller == null) return;
            _caller.gameObject.SetActive(Mode == State.Ringing);
            _feed.gameObject.SetActive(Mode == State.Feed);
            if (Mode == State.Ringing)
            {
                float s = 0.022f * (1 + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 6f)));
                _ring.localScale = new Vector3(s, s, 1);
            }
            else if (Mode == State.Feed)
            {
                // thumb-flicked feed: fast bursts, then a pause
                float speed = 0.06f + 0.18f * Mathf.Max(0, Mathf.Sin(Time.time * 3.1f));
                foreach (var c in _cards)
                {
                    var p = c.localPosition;
                    p.y += speed * Time.deltaTime;
                    if (p.y > H / 2 - 0.014f) p.y -= _cards.Count * 0.034f;
                    c.localPosition = p;
                    c.gameObject.SetActive(p.y > -H / 2 + 0.014f);
                }
            }
        }
    }
}
