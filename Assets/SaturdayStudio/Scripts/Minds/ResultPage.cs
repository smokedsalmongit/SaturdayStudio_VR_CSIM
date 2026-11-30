using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// The progress result page shown when the morning is over (13:00 or all chores done):
    /// a bar per chore, a stacked bar of where the three hours went, and the key counts.
    /// Built in a 1.2 × 0.66 layout (the TV screen); local +z faces the viewer, so the viewer's right is local -x.
    /// Shown on the TV and, larger, in the intro room next to the "play again" menu.
    /// </summary>
    public class ResultPage : MonoBehaviour
    {
        public const float W = 1.2f, H = 0.66f;

        private static readonly Color AdhdColor = new Color(0.73f, 0.65f, 1f);
        private static readonly Color OcdColor = new Color(0.5f, 0.82f, 0.76f);
        private static readonly Color Done = new Color(0.45f, 0.82f, 0.6f);
        private static readonly Color Partly = new Color(0.95f, 0.76f, 0.38f);
        private static readonly Color None = new Color(0.9f, 0.42f, 0.38f);
        private static readonly Color Track = new Color(0.2f, 0.25f, 0.3f);
        private static readonly Color Chores = new Color(0.45f, 0.82f, 0.68f);
        private static readonly Color Spare = new Color(0.55f, 0.6f, 0.65f);

        private Material _baseMat;
        private readonly List<(Transform pivot, Vector3 target)> _bars = new List<(Transform, Vector3)>();
        private float _t;

        /// <summary>Builds the page for the finished morning under <paramref name="parent"/>.</summary>
        public static ResultPage Create(Transform parent, Vector3 localPos, Quaternion localRot, float scale, bool backdrop)
        {
            var go = new GameObject("Result Page");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one * scale;
            var page = go.AddComponent<ResultPage>();
            page.Build(backdrop);
            return page;
        }

        private static Vector3 At(float right, float up, float z = 0.004f) => new Vector3(-right, up, z);

        private void Build(bool backdrop)
        {
            _baseMat = Resources.Load<Material>("MindGlow");
            var mind = MindState.Current;
            if (!MindState.Results.TryGetValue(mind, out var log)) return;
            bool adhd = mind == Mind.ADHD;
            var accent = adhd ? AdhdColor : OcdColor;

            if (backdrop)
            {
                Quad("Backdrop", At(0, 0, -0.004f), new Vector2(W + 0.08f, H + 0.08f), new Color(0.06f, 0.08f, 0.11f), 0.5f);
                Quad("Accent", At(0, H / 2 + 0.035f, -0.002f), new Vector2(W + 0.08f, 0.012f), accent, 1.2f);
            }

            // ---- header ----
            bool allDone = log.ChoresDone == log.ChoresTotal;
            Text(allDone ? $"<b>All done at {MindState.ClockText(log.EndMinute)}</b>" : "<b>13:00 · the doorbell rings</b>",
                At(0, 0.275f), new Vector2(W - 0.06f, 0.08f), 0.46f, TextAlignmentOptions.Center, Color.white);
            Text($"{MindState.Describe(mind, log.Level)}   ·   {log.ChoresDone} of {log.ChoresTotal} chores done",
                At(0, 0.212f), new Vector2(W - 0.06f, 0.05f), 0.25f, TextAlignmentOptions.Center, accent);

            // ---- left: chores ----
            const float lx = -0.56f; // left edge of the left column (viewer's left)
            Text("<b>CHORES</b>", At(lx + 0.24f, 0.15f), new Vector2(0.48f, 0.04f), 0.2f, TextAlignmentOptions.Left, new Color(0.7f, 0.75f, 0.8f));
            var c = log.Chores;
            var rows = new List<(string, float, string)>
            {
                ("Dishes", c.DishesTotal > 0 ? (c.DishesClean + c.DishesRacked) / (2f * c.DishesTotal) : 1f, $"{c.DishesRacked}/{c.DishesTotal}"),
                ("Bed", c.BedMade ? 1f : 0f, c.BedMade ? "made" : "unmade"),
                ("Laundry", c.ClothesTotal > 0 ? (c.Washed + c.Hung) / (2f * c.ClothesTotal) : 1f, $"{c.Hung}/{c.ClothesTotal}"),
            };
            if (c.StainsTotal > 0) rows.Add(("Floor", c.StainsClean / (float)c.StainsTotal, $"{c.StainsClean}/{c.StainsTotal}"));
            for (int i = 0; i < rows.Count; i++)
            {
                var (name, f, detail) = rows[i];
                float y = 0.09f - i * 0.065f;
                var col = f >= 1f ? Done : f > 0f ? Partly : None;
                Text(name, At(lx + 0.08f, y), new Vector2(0.16f, 0.05f), 0.22f, TextAlignmentOptions.Left, Color.white);
                Bar(lx + 0.17f, y, 0.25f, 0.032f, new[] { (Mathf.Clamp01(f), col) });
                Text($"{Mathf.RoundToInt(f * 100)}%  <size=75%><color=#9AA4AA>{detail}</color></size>", At(lx + 0.5f, y),
                    new Vector2(0.14f, 0.05f), 0.2f, TextAlignmentOptions.Left, col);
            }

            // ---- right: where the time went ----
            const float rx = 0.04f, rw = 0.52f;
            Text("<b>WHERE THE 3 HOURS WENT</b>", At(rx + rw / 2, 0.15f), new Vector2(rw, 0.04f), 0.2f, TextAlignmentOptions.Left, new Color(0.7f, 0.75f, 0.8f));
            var segs = new List<(string label, float minutes, Color color)>();
            if (adhd)
            {
                segs.Add(($"phone  ·  {log.PhonePickups}×", log.PhoneMinutes, new Color(0.98f, 0.45f, 0.62f)));
                segs.Add(($"zoned out  ·  {log.ZoneOuts}×", log.ZoneOutMinutes, new Color(0.62f, 0.56f, 0.82f)));
            }
            else
            {
                segs.Add(($"washing hands  ·  {log.HandWashes}×", log.WashMinutes, new Color(0.42f, 0.72f, 0.95f)));
                segs.Add(($"checking  ·  {log.Checks}×", log.CheckMinutes, new Color(0.95f, 0.62f, 0.35f)));
                segs.Add(($"straightening  ·  {log.Aligns}×", log.AlignMinutes, new Color(0.85f, 0.85f, 0.45f)));
            }
            float lost = 0;
            foreach (var s in segs) lost += s.minutes;
            float end = Mathf.Max(log.EndMinute, lost);
            segs.Add(("chores", Mathf.Max(0, end - lost), Chores));
            if (MindState.DayMinutes - end > 1f) segs.Add(("time to spare", MindState.DayMinutes - end, Spare));

            var parts = new List<(float, Color)>();
            foreach (var s in segs) parts.Add((s.minutes / MindState.DayMinutes, s.color));
            Bar(rx, 0.09f, rw, 0.05f, parts.ToArray());
            for (int i = 0; i < segs.Count; i++)
            {
                float y = 0.025f - i * 0.048f;
                Quad("Key", At(rx + 0.012f, y), new Vector2(0.022f, 0.022f), segs[i].color, 1f);
                Text(segs[i].label, At(rx + 0.04f + 0.17f, y), new Vector2(0.34f, 0.045f), 0.2f, TextAlignmentOptions.Left, Color.white);
                Text($"{Mathf.RoundToInt(segs[i].minutes)} min", At(rx + rw - 0.07f, y), new Vector2(0.14f, 0.045f), 0.2f, TextAlignmentOptions.Right, new Color(0.8f, 0.84f, 0.86f));
            }

            // ---- footer: the other counts and the comparison ----
            string extra = adhd
                ? $"pulled to another chore {log.TaskPulls}×  ·  laundry forgotten and rewashed {log.Rewashes}×  ·  dishes broken {log.Broken}"
                : $"panic spikes {log.PanicAttacks}×  ·  dishes washed again {log.ExtraDishWashes}×  ·  urges resisted {log.Resists}×  ·  dishes broken {log.Broken}";
            Text(extra, At(0, -0.215f), new Vector2(W - 0.06f, 0.04f), 0.18f, TextAlignmentOptions.Center, new Color(0.75f, 0.79f, 0.82f));
            string closing = MindState.Results.Count < 2
                ? (adhd ? "Time slipped away <i>between</i> the tasks.  Now live the same morning as VS2 · OCD."
                        : "Time got stuck <i>inside</i> the tasks.  Now live the same morning as VS1 · ADHD.")
                : "Same chores, opposite reasons: time lost between tasks (ADHD) and inside them (OCD).";
            Text(closing, At(0, -0.27f), new Vector2(W - 0.06f, 0.05f), 0.21f, TextAlignmentOptions.Center, accent);
        }

        /// <summary>A track with one or more coloured parts filling it from the viewer's left; animated in.</summary>
        private void Bar(float left, float y, float width, float height, (float fraction, Color color)[] parts)
        {
            Quad("Track", At(left + width / 2, y, 0.002f), new Vector2(width, height), Track, 0.4f);
            float x = left;
            foreach (var (fraction, color) in parts)
            {
                float w = width * Mathf.Clamp01(fraction);
                if (w <= 0.0005f) continue;
                var pivot = new GameObject("Fill").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = At(x, y, 0.003f);
                var q = Quad("Part", Vector3.zero, Vector2.one, color, 1f);
                q.SetParent(pivot, false);
                q.localPosition = new Vector3(-0.5f, 0, 0); // grows towards the viewer's right
                var target = new Vector3(w, height, 1);
                pivot.localScale = new Vector3(0, height, 1);
                _bars.Add((pivot, target));
                x += w;
            }
        }

        private void Update()
        {
            if (_t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.deltaTime / 1.6f);
            float e = 1f - Mathf.Pow(1f - _t, 3f);
            foreach (var (pivot, target) in _bars)
                if (pivot != null) pivot.localScale = new Vector3(target.x * e, target.y, 1);
        }

        private Transform Quad(string name, Vector3 local, Vector2 size, Color color, float glow)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0, 180, 0); // quads are visible from their -z side
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = go.GetComponent<Renderer>();
            var m = new Material(_baseMat != null ? _baseMat : r.sharedMaterial) { color = color };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * glow);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private TextMeshPro Text(string text, Vector3 local, Vector2 size, float fontSize, TextAlignmentOptions align, Color color)
        {
            var t = new GameObject("Text").AddComponent<TextMeshPro>();
            t.transform.SetParent(transform, false);
            t.transform.localPosition = local;
            t.transform.localRotation = Quaternion.Euler(0, 180, 0); // TMP reads from its -z side
            t.rectTransform.sizeDelta = size;
            t.fontSize = fontSize;
            t.enableAutoSizing = true;
            t.fontSizeMin = fontSize * 0.5f;
            t.fontSizeMax = fontSize;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = color;
            t.text = text;
            return t;
        }
    }
}
