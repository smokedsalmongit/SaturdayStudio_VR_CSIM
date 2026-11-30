using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// The sound of the flat and the street, plus the physical behaviour of the props:
    /// street ambience through the windows (traffic, cars passing, horns, a siren, birds, voices, a dog),
    /// footsteps, running water, and on every movable thing: foley (pick-up and impact sounds by material),
    /// breakable dishes, and pillows / baskets that rest still instead of jittering.
    /// </summary>
    public class Soundscape : MonoBehaviour
    {
        public static Soundscape Instance { get; private set; }

        /// <summary>A street sound happened (kind, where). The minds react to it.</summary>
        public static event System.Action<string, Vector3> StreetEvent;

        private Vector3 _street, _outward;
        private float _nextEvent;
        private Vector3 _lastHead;
        private float _stepDistance;
        private GameObject _stream;
        private AudioSource _water;

        private void Awake() => Instance = this;

        private void OnDestroy() => StreetEvent = null;

        private void Start()
        {
            foreach (var g in FindObjectsByType<Grabbable>(FindObjectsInactive.Include)) Equip(g.gameObject);

            // street: beyond the windows (the city spot), at the height of the flat
            if (Spots.Find("City") != null)
            {
                _street = new Vector3(0.9f, 1.4f, -7.4f); // the balcony door of the flat; the street is beyond it (-z)
                _outward = Vector3.back;
            }
            else
            {
                _street = new Vector3(3.1f, 1.5f, -0.9f); // the window of the procedural room
                _outward = Vector3.right;
            }
            var lateral = Vector3.Cross(Vector3.up, _outward);
            foreach (float side in new[] { -1.6f, 1.6f })
            {
                var go = new GameObject("Street Ambience");
                go.transform.position = _street + lateral * side + _outward * 0.6f;
                var s = Sfx.Loop(go, Sfx.Traffic, 0.55f, 16f);
                s.minDistance = 2.5f;
                s.time = side > 0 ? 6f : 0f;
                s.Play();
            }
            // a faint bed everywhere, so the city is never quite silent
            var bed = Sfx.Loop(gameObject, Sfx.Traffic, 0.07f, 1, false);
            bed.Play();

            _nextEvent = Time.time + 4f;
            _stream = GameObject.Find("Water Stream");
            if (_stream != null)
            {
                var w = new GameObject("Water Sound");
                w.transform.position = _stream.transform.position;
                _water = Sfx.Loop(w, Sfx.WaterLoop, 0.6f, 6f);
            }
        }

        /// <summary>Foley on everything movable; dishes can break; soft things rest still.</summary>
        public static void Equip(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) return;
            if (go.GetComponent<Foley>() == null) go.AddComponent<Foley>();
            string n = go.name;
            if ((n.Contains("Plate") || n.Contains("Bowl") || n.Contains("Mug") || n.Contains("Glass")) && !n.Contains("Fruit") && go.GetComponent<Breakable>() == null)
                go.AddComponent<Breakable>();
            if ((n.Contains("Pillow") || n.Contains("Basket")) && go.GetComponent<RestStable>() == null)
                go.AddComponent<RestStable>();
        }

        private void Update()
        {
            StreetSounds();
            Footsteps();
            if (_water != null && _stream != null)
            {
                bool on = _stream.activeInHierarchy;
                if (on && !_water.isPlaying) _water.Play();
                else if (!on && _water.isPlaying) _water.Stop();
            }
        }

        private void StreetSounds()
        {
            if (Time.time < _nextEvent) return;
            _nextEvent = Time.time + Random.Range(5f, 14f);
            var lateral = Vector3.Cross(Vector3.up, _outward);
            var pos = _street + _outward * Random.Range(4f, 9f) + lateral * Random.Range(-6f, 6f) - Vector3.up * Random.Range(0f, 3f);
            float r = Random.value;
            string kind;
            if (r < 0.36f) { kind = "car"; Sfx.At(Sfx.CarPass, pos, 0.9f, Random.Range(0.85f, 1.15f), 22f); }
            else if (r < 0.52f) { kind = "horn"; Sfx.At(Sfx.Horn, pos, 0.75f, Random.Range(0.9f, 1.1f), 22f); }
            else if (r < 0.62f) { kind = "siren"; Sfx.At(Sfx.Siren, pos, 0.6f, 1f, 30f); }
            else if (r < 0.78f) { kind = "birds"; Sfx.At(Sfx.Birds, _street + _outward * 1.5f + lateral * Random.Range(-2f, 2f), 0.5f, Random.Range(0.9f, 1.2f), 12f); }
            else if (r < 0.92f) { kind = "voices"; Sfx.At(Sfx.Voices, pos, 0.7f, Random.Range(0.85f, 1.1f), 18f); }
            else { kind = "dog"; Sfx.At(Sfx.DogBark, pos, 0.6f, Random.Range(0.9f, 1.15f), 20f); }
            StreetEvent?.Invoke(kind, pos);
        }

        private void Footsteps()
        {
            var head = MindInput.Head;
            if (head == null) return;
            var p = head.position;
            var flat = new Vector3(p.x - _lastHead.x, 0, p.z - _lastHead.z);
            _lastHead = p;
            float d = flat.magnitude;
            if (d > 0.5f) return; // a teleport, not a step
            float speed = d / Mathf.Max(Time.deltaTime, 0.001f);
            if (speed < 0.25f) { _stepDistance = Mathf.Min(_stepDistance, 0.3f); return; }
            _stepDistance += d;
            if (_stepDistance < 0.62f) return;
            _stepDistance = 0;
            Sfx.At(Sfx.Footstep, new Vector3(p.x, 0.02f, p.z), Mathf.Lerp(0.25f, 0.5f, speed / 3f), Random.Range(0.88f, 1.12f), 6f);
        }
    }

    /// <summary>Pick-up and impact sounds that match what the object is made of.</summary>
    public class Foley : MonoBehaviour
    {
        private enum Kind { Ceramic, Glass, Metal, Cloth, Plastic, Soft }

        private Kind _kind;
        private Rigidbody _rb;
        private bool _held;
        private float _last;

        private void Start()
        {
            _rb = GetComponent<Rigidbody>();
            string n = name;
            _kind = n.Contains("Plate") || n.Contains("Bowl") || n.Contains("Mug") || n.Contains("Vase") ? Kind.Ceramic
                : n.Contains("Bottle") || n.Contains("Glass") ? Kind.Glass
                : n.Contains("Pan") ? Kind.Metal
                : n.Contains("Clothes") || n.Contains("Pillow") || n.Contains("Sock") || n.Contains("Towel") || n.Contains("Shirt") ? Kind.Cloth
                : n.Contains("Apple") ? Kind.Soft
                : Kind.Plastic;
            _last = Time.time + 1.5f; // quiet while everything settles at the start
        }

        private void Update()
        {
            bool held = GrabState.IsHeld(_rb);
            if (held && !_held) Play(0.4f, true);
            _held = held;
        }

        private void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 0.4f || Time.time - _last < 0.09f) return;
            Play(Mathf.Clamp01(v / 3.5f), false);
        }

        private void Play(float volume, bool pickUp)
        {
            _last = Time.time;
            AudioClip clip = _kind switch
            {
                Kind.Ceramic => Sfx.Clink,
                Kind.Glass => Sfx.GlassClink,
                Kind.Metal => Sfx.Metal,
                Kind.Cloth => Sfx.Cloth,
                Kind.Soft => Sfx.Thud,
                _ => Sfx.Plastic,
            };
            if (pickUp && _kind != Kind.Cloth) { clip = _kind == Kind.Metal ? Sfx.Metal : Sfx.Plastic; volume *= 0.5f; }
            Sfx.At(clip, transform.position, volume, Random.Range(0.9f, 1.12f), 7f);
            if (!pickUp && _kind != Kind.Cloth && volume > 0.3f) Sfx.At(Sfx.Thud, transform.position, volume * 0.5f, Random.Range(0.9f, 1.1f), 6f);
        }
    }

    /// <summary>
    /// Dishes that shatter when they hit something hard enough (a fall from the table or the hand).
    /// The pieces stay on the floor and have to be picked up one by one (hand on a piece / desktop: aim + E).
    /// </summary>
    public class Breakable : MonoBehaviour
    {
        /// <summary>A dish broke (the dish, where, the pieces left on the floor).</summary>
        public static event System.Action<Dish, Vector3, List<GameObject>> Broke;
        /// <summary>A piece was picked up; the int is how many pieces are still lying around.</summary>
        public static event System.Action<int> ShardCollected;

        public static readonly List<GameObject> Shards = new List<GameObject>();
        private static readonly Dictionary<GameObject, Hotspot> SpotOf = new Dictionary<GameObject, Hotspot>();
        public static float BreakSpeed = 3.0f;

        private Rigidbody _rb;
        private float _since;
        private bool _broken;
        private static Mesh _shardMesh;

        private void Start()
        {
            _rb = GetComponent<Rigidbody>();
            _since = Time.time + 2.5f;
        }

        private void OnDestroy() => Shards.RemoveAll(s => s == null);

        private void OnCollisionEnter(Collision c)
        {
            if (_broken || Time.time < _since || _rb == null || _rb.isKinematic || GrabState.IsHeld(_rb)) return;
            if (c.rigidbody != null && c.rigidbody.GetComponent<Breakable>() == null && c.rigidbody.mass < 0.3f) return; // soft things don't break it
            if (c.relativeVelocity.magnitude < BreakSpeed) return;
            Break(c.contactCount > 0 ? c.GetContact(0).point : transform.position);
        }

        public void Break(Vector3 at)
        {
            if (_broken) return;
            _broken = true;
            var r = GetComponent<Renderer>();
            var mat = r != null ? r.sharedMaterial : null;
            float size = r != null ? r.bounds.extents.magnitude : 0.1f;
            var pieces = new List<GameObject>();
            int count = Random.Range(6, 10);
            for (int i = 0; i < count; i++)
            {
                var s = new GameObject("Shard");
                s.transform.position = at + Random.insideUnitSphere * size * 0.4f + Vector3.up * 0.03f;
                s.transform.rotation = Random.rotation;
                float k = Random.Range(0.5f, 1.3f) * Mathf.Clamp(size, 0.06f, 0.14f);
                s.transform.localScale = new Vector3(k, k * 0.12f, k * Random.Range(0.6f, 1.1f));
                s.AddComponent<MeshFilter>().sharedMesh = ShardMesh();
                var mr = s.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                var col = s.AddComponent<BoxCollider>();
                col.size = new Vector3(0.9f, 1f, 0.9f);
                var rb = s.AddComponent<Rigidbody>();
                rb.mass = 0.03f;
                rb.linearDamping = 0.4f;
                rb.angularDamping = 0.6f;
                var v = Random.onUnitSphere;
                v.y = Mathf.Abs(v.y) * 0.6f + 0.2f;
                rb.linearVelocity = v * Random.Range(0.8f, 2.2f);
                rb.angularVelocity = Random.insideUnitSphere * 12f;
                var shard = s;
                var spot = Hotspot.Create("Shard", s.transform.position, 0.11f, "Pick up the piece", "Picking it up…", 0.45f,
                    () => Collect(shard), () => shard != null, s.transform);
                SpotOf[s] = spot;
                pieces.Add(s);
                Shards.Add(s);
            }
            Sfx.At(Sfx.Shatter, at, 1f, Random.Range(0.92f, 1.08f), 14f);
            MindInput.Buzz(0.7f, 0.15f, true, true);
            var dish = GetComponent<Dish>();
            if (MindState.Instance != null) MindState.Instance.Log.Broken++;
            Broke?.Invoke(dish, at, pieces);
            gameObject.SetActive(false);
            ChoreBoard.Changed();
            Destroy(gameObject, 0.1f);
        }

        private static void Collect(GameObject shard)
        {
            if (shard == null) return;
            Sfx.At(Sfx.Clink, shard.transform.position, 0.35f, 1.3f, 5f);
            Shards.Remove(shard);
            if (SpotOf.TryGetValue(shard, out var spot) && spot != null) Destroy(spot.gameObject);
            SpotOf.Remove(shard);
            Destroy(shard);
            Shards.RemoveAll(s => s == null);
            ShardCollected?.Invoke(Shards.Count);
        }

        /// <summary>An irregular flat wedge (unit size, scaled per piece).</summary>
        private static Mesh ShardMesh()
        {
            if (_shardMesh != null) return _shardMesh;
            var top = new[] { new Vector3(-0.5f, 0.5f, -0.4f), new Vector3(0.45f, 0.5f, -0.5f), new Vector3(0.2f, 0.5f, 0.5f), new Vector3(-0.35f, 0.5f, 0.3f) };
            var v = new List<Vector3>();
            var t = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            Vector3 D(Vector3 p) => new Vector3(p.x * 0.92f, -0.5f, p.z * 0.92f);
            Tri(top[0], top[2], top[1]); Tri(top[0], top[3], top[2]);
            Tri(D(top[0]), D(top[1]), D(top[2])); Tri(D(top[0]), D(top[2]), D(top[3]));
            for (int i = 0; i < 4; i++)
            {
                var a = top[i]; var b = top[(i + 1) % 4];
                Tri(a, b, D(b)); Tri(a, D(b), D(a));
            }
            _shardMesh = new Mesh { name = "Shard" };
            _shardMesh.SetVertices(v);
            _shardMesh.SetTriangles(t, 0);
            _shardMesh.RecalculateNormals();
            _shardMesh.RecalculateBounds();
            return _shardMesh;
        }
    }

    /// <summary>
    /// Soft things (pillows, baskets) sit still until you pick them up: they settle onto the surface below them,
    /// rest frozen, and come back to life when grabbed. No more jittering or sliding pillows.
    /// </summary>
    public class RestStable : MonoBehaviour
    {
        private Rigidbody _rb;
        private bool _resting, _held;
        private float _still;

        private void Start()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.linearDamping = 0.6f;
            _rb.angularDamping = 4f;
            var pm = new PhysicsMaterial("Soft") { dynamicFriction = 0.9f, staticFriction = 1f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum };
            foreach (var c in GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.sharedMaterial = pm;
            SettleDown();
            Rest();
        }

        /// <summary>Put it exactly on whatever is below it (sofa, bed, floor), upright.</summary>
        private void SettleDown()
        {
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            Physics.SyncTransforms();
            var cols = GetComponentsInChildren<Collider>();
            if (cols.Length == 0) return;
            var b = cols[0].bounds;
            foreach (var c in cols) if (!c.isTrigger) b.Encapsulate(c.bounds);
            var hits = Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.3f, b.center.z), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
            {
                if (h.rigidbody == _rb || h.collider.transform.IsChildOf(transform)) continue;
                if (h.point.y > b.max.y + 0.05f) continue; // something above it
                best = Mathf.Max(best, h.point.y);
            }
            if (best == float.MinValue) return;
            transform.position += Vector3.up * (best - b.min.y + 0.003f);
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0); // lying flat
        }

        private void Rest()
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
            _resting = true;
        }

        private void Update()
        {
            bool held = GrabState.IsHeld(_rb);
            if (held) { _held = true; _resting = false; return; }
            if (_held)
            {
                // let go: fall and land naturally
                _held = false;
                _rb.isKinematic = false;
                _rb.WakeUp();
                _still = 0;
                return;
            }
            if (_resting || !gameObject.activeInHierarchy) return;
            if (_rb.isKinematic) { _resting = true; return; } // someone else froze it (rack, washer…)
            _still = _rb.linearVelocity.sqrMagnitude < 0.0025f && _rb.angularVelocity.sqrMagnitude < 0.04f ? _still + Time.deltaTime : 0;
            if (_still > 0.6f) Rest();
        }
    }
}
