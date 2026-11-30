using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// An analogue clock standing on top of the TV (next to the to-do list) showing the in-game time (10:00 → 13:00). It ticks quietly;
    /// in VS1 its hands race during a zone-out, in VS2 it simply keeps going while the rituals eat the minutes.
    /// </summary>
    public class WallClock : MonoBehaviour
    {
        private Vector3 Center;
        private const float Radius = 0.19f; // geometry size; the whole clock is scaled to its real size

        private Transform _hour, _minute;
        private float _nextTick;

        private void Start()
        {
            var root = new GameObject("TV Clock").transform;
            Place(root, out float size);
            root.localScale = Vector3.one * (size / Radius);
            Center = root.position;

            // a small wooden foot so the clock stands on the TV
            Part(PrimitiveType.Cube, "Foot", root, new Vector3(0, -Radius * 1.02f - 0.017f, -0.03f), Quaternion.identity,
                new Vector3(Radius * 1.3f, 0.034f, 0.11f), new Color(0.45f, 0.31f, 0.2f));
            Part(PrimitiveType.Cylinder, "Rim", root, new Vector3(0, 0, -0.008f), Quaternion.Euler(90, 0, 0),
                new Vector3(Radius * 2.15f, 0.012f, Radius * 2.15f), new Color(0.24f, 0.27f, 0.29f));
            Part(PrimitiveType.Cylinder, "Face", root, new Vector3(0, 0, 0.002f), Quaternion.Euler(90, 0, 0),
                new Vector3(Radius * 2f, 0.013f, Radius * 2f), new Color(0.98f, 0.97f, 0.94f));
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * Radius * 0.82f;
                bool major = i % 3 == 0;
                Part(PrimitiveType.Cube, "Mark", root, p + new Vector3(0, 0, 0.018f), Quaternion.Euler(0, 0, -i * 30f),
                    new Vector3(major ? 0.014f : 0.007f, major ? 0.045f : 0.03f, 0.004f), new Color(0.2f, 0.22f, 0.24f));
            }
            _hour = Hand("Hour Hand", root, 0.1f, 0.016f, 0.022f, new Color(0.15f, 0.16f, 0.18f));
            _minute = Hand("Minute Hand", root, 0.15f, 0.01f, 0.026f, new Color(0.15f, 0.16f, 0.18f));
            Part(PrimitiveType.Cylinder, "Cap", root, new Vector3(0, 0, 0.03f), Quaternion.Euler(90, 0, 0),
                new Vector3(0.025f, 0.005f, 0.025f), new Color(0.75f, 0.35f, 0.25f));
            Set(0);
        }

        /// <summary>
        /// Stands the clock on top of the TV, centred on the screen and facing the same way (local +z towards the viewer).
        /// Falls back to the old wall spot when there is no TV.
        /// </summary>
        private static void Place(Transform root, out float radius)
        {
            radius = 0.12f;
            var spot = Spots.Find("TV Screen");
            var tv = GameObject.Find("TV");
            Vector3 topCenter;
            Quaternion rot;
            if (spot != null)
            {
                rot = spot.rotation;
                // the screen content is 0.70 high in its own units, scaled by the spot (see TvScreen)
                topCenter = spot.position + spot.up * (0.35f * spot.localScale.y) - spot.forward * 0.02f;
            }
            else if (tv != null && tv.GetComponent<Renderer>() != null)
            {
                var b = tv.GetComponent<Renderer>().bounds;
                rot = Quaternion.identity;
                topCenter = new Vector3(b.center.x, b.max.y, b.center.z);
            }
            else
            {
                root.position = Spots.Pos("Clock", new Vector3(-0.2f, 1.95f, 2.49f));
                root.rotation = Spots.Rot("Clock", Quaternion.Euler(0, 180, 0));
                radius = 0.19f;
                return;
            }
            // find the real top of the TV casing just above the screen
            float top = topCenter.y + 0.03f;
            bool found = false;
            var from = topCenter + Vector3.up * 0.25f;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 0.4f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.point.y > topCenter.y - 0.01f && hit.point.y < topCenter.y + 0.15f && hit.rigidbody == null)
                {
                    top = found ? Mathf.Max(top, hit.point.y) : hit.point.y;
                    found = true;
                }
            root.rotation = rot;
            root.position = new Vector3(topCenter.x, top + radius * 1.02f + 0.034f * radius / Radius, topCenter.z);
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 local, Quaternion rot, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = new Material(r.sharedMaterial) { color = color };
            return go;
        }

        /// <summary>A hand pivoting at the centre: the visible bar is offset upwards inside an empty pivot.</summary>
        private static Transform Hand(string name, Transform parent, float length, float width, float z, Color color)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(0, 0, z);
            Part(PrimitiveType.Cube, "Bar", pivot, new Vector3(0, length * 0.4f, 0), Quaternion.identity, new Vector3(width, length, 0.004f), color);
            return pivot;
        }

        private void Set(float minutesSince10)
        {
            float total = 10 * 60 + minutesSince10;
            // the clock faces into the room (rotated 180°), so +angle reads clockwise for someone looking at it
            if (_minute != null) _minute.localRotation = Quaternion.Euler(0, 0, (total % 60f) * 6f);
            if (_hour != null) _hour.localRotation = Quaternion.Euler(0, 0, ((total / 60f) % 12f) * 30f);
        }

        private void Update()
        {
            var ms = MindState.Instance;
            if (ms == null) return;
            Set(ms.Minute);
            if (ms.Running && Time.time >= _nextTick)
            {
                // ticks speed up with the clock (a zone-out makes it race)
                _nextTick = Time.time + 1f / Mathf.Max(1f, ms.ClockSpeed);
                MindAudio.PlayAt(MindAudio.Tick, Center, 0.25f, 3.5f);
            }
        }
    }
}
