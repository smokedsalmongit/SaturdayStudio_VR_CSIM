using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// Foley and street sounds, synthesised in code like the rest of the project's audio (no audio files):
    /// impacts by material, a shattering plate, footsteps, cloth, scrubbing hands, running water, the washer,
    /// city traffic, horns, a siren, birds, voices, a phone ringtone and panic breathing.
    /// </summary>
    public static class Sfx
    {
        private const int Rate = 44100;
        private static readonly System.Collections.Generic.Dictionary<string, AudioClip> Cache = new System.Collections.Generic.Dictionary<string, AudioClip>();

        private static AudioClip Get(string name, float seconds, System.Func<float, System.Random, float> f, int seed = 1)
        {
            if (Cache.TryGetValue(name, out var c) && c != null) return c;
            var rng = new System.Random(seed);
            _lp1 = _lp2 = _lp3 = 0;
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(f(i / (float)Rate, rng), -1f, 1f);
            c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            Cache[name] = c;
            return c;
        }

        private static float N(System.Random r) => (float)r.NextDouble() * 2 - 1;
        private static float Sin(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);

        // a tiny filter state per generator (generators run one at a time, on the main thread)
        private static float _lp1, _lp2, _lp3;
        private static float Lp(ref float s, float x, float a) => s += (x - s) * a;

        /// <summary>Loops fade in and out at the ends so they repeat without a click.</summary>
        private static float LoopEnv(float t, float len) => Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((len - t) / 0.05f);

        // ---------- impacts ----------

        public static AudioClip Clink => Get("clink", 0.35f, (t, r) =>
            (Sin(2350, t) * 0.5f + Sin(3720, t) * 0.3f + Sin(5900, t) * 0.15f) * Mathf.Exp(-t * 18) * 0.6f + N(r) * Mathf.Exp(-t * 300) * 0.3f);

        public static AudioClip GlassClink => Get("glass", 0.4f, (t, r) =>
            (Sin(3300, t) * 0.5f + Sin(5150, t) * 0.35f) * Mathf.Exp(-t * 12) * 0.5f + N(r) * Mathf.Exp(-t * 400) * 0.25f);

        public static AudioClip Metal => Get("metal", 0.8f, (t, r) =>
            (Sin(520, t) * 0.5f + Sin(1213, t) * 0.35f + Sin(2051, t) * 0.25f) * Mathf.Exp(-t * 6) * 0.5f + N(r) * Mathf.Exp(-t * 200) * 0.3f);

        public static AudioClip Thud => Get("thud", 0.18f, (t, r) =>
            Sin(85 - t * 150, t) * Mathf.Exp(-t * 28) * 0.8f + Lp(ref _lp1, N(r), 0.08f) * Mathf.Exp(-t * 40) * 1.2f);

        public static AudioClip Plastic => Get("plastic", 0.12f, (t, r) =>
            Lp(ref _lp1, N(r), 0.35f) * Mathf.Exp(-t * 60) * 0.8f + Sin(900, t) * Mathf.Exp(-t * 50) * 0.2f);

        public static AudioClip Cloth => Get("cloth", 0.45f, (t, r) =>
        {
            float x = Lp(ref _lp1, N(r), 0.25f) - Lp(ref _lp2, N(r), 0.02f);
            float env = Mathf.Sin(Mathf.PI * t / 0.45f) * (0.6f + 0.4f * Mathf.PerlinNoise(t * 40f, 3f));
            return x * env * 0.55f;
        }, 4);

        /// <summary>A plate shattering: a hard crack, then many small pieces ringing and skittering.</summary>
        public static AudioClip Shatter => Get("shatter", 1.4f, (t, r) =>
        {
            float crack = N(r) * Mathf.Exp(-t * 35) * 0.9f;
            float ring = 0;
            for (int k = 0; k < 9; k++)
            {
                float start = k * 0.05f + (k * 37 % 11) * 0.012f;
                if (t < start) continue;
                float lt = t - start;
                ring += Sin(2100 + k * 517 % 3900, lt) * Mathf.Exp(-lt * (14 + k * 2)) * 0.18f;
            }
            float skitter = (r.NextDouble() < 0.004 * Mathf.Exp(-t * 2.5f) ? 1 : 0) * N(r);
            _lp1 += (skitter - _lp1) * 0.6f;
            return crack + ring + _lp1 * 0.8f;
        }, 7);

        // ---------- the body ----------

        public static AudioClip Footstep => Get("step", 0.2f, (t, r) =>
            Sin(70, t) * Mathf.Exp(-t * 30) * 0.7f + Lp(ref _lp1, N(r), 0.15f) * Mathf.Exp(-t * 45) * 1.0f + N(r) * Mathf.Exp(-t * 250) * 0.15f);

        public static AudioClip Scrub => Get("scrub", 1.6f, (t, r) =>
        {
            float x = Lp(ref _lp1, N(r), 0.45f) - Lp(ref _lp2, N(r), 0.05f);
            float rub = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2 * 2.6f);
            return x * rub * 0.35f * LoopEnv(t, 1.6f);
        }, 11);

        public static AudioClip PanicBreath => Get("panicbreath", 1.1f, (t, r) =>
        {
            float x = Lp(ref _lp1, N(r), 0.3f);
            float ph = t % 0.55f;
            float env = ph < 0.22f ? Mathf.Sin(Mathf.PI * ph / 0.22f) : Mathf.Sin(Mathf.PI * (ph - 0.22f) / 0.33f) * 0.7f;
            return x * env * 0.45f;
        }, 13);

        public static AudioClip Ringing => Get("tinnitus", 3f, (t, r) => Sin(6200, t) * 0.08f * LoopEnv(t, 3f));

        // ---------- the flat ----------

        public static AudioClip WaterLoop => Get("waterloop", 3f, (t, r) =>
        {
            float hiss = Lp(ref _lp1, N(r), 0.5f) - Lp(ref _lp2, N(r), 0.03f);
            float gurgle = 0.75f + 0.25f * Mathf.PerlinNoise(t * 9f, 1f);
            return hiss * gurgle * 0.35f * LoopEnv(t, 3f);
        }, 17);

        public static AudioClip WasherHum => Get("washer", 4f, (t, r) =>
        {
            float hum = Sin(50, t) * 0.35f + Sin(100, t) * 0.2f + Sin(150, t) * 0.06f;
            float slosh = Lp(ref _lp1, N(r), 0.04f) * (0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2 * 0.75f));
            return (hum * 0.6f + slosh * 2.2f) * 0.5f * LoopEnv(t, 4f);
        }, 19);

        public static AudioClip Ringtone => Get("ringtone", 2.4f, (t, r) =>
        {
            // a bright, insistent marimba-like phrase, twice
            float[] notes = { 1318.5f, 1568f, 1975.5f, 1568f, 2637f, 1975.5f };
            float lt = t % 1.2f;
            int i = Mathf.Min(notes.Length - 1, (int)(lt / 0.13f));
            float nt = lt - i * 0.13f;
            if (lt > notes.Length * 0.13f) return 0;
            float f = notes[i];
            return (Sin(f, nt) + 0.4f * Sin(f * 4f, nt)) * Mathf.Exp(-nt * 14) * 0.45f;
        });

        public static AudioClip Ping => Get("ping", 0.5f, (t, r) =>
            (Sin(1760, t) * Mathf.Exp(-t * 10) + (t > 0.09f ? Sin(2637, t - 0.09f) * Mathf.Exp(-(t - 0.09f) * 9) : 0)) * 0.35f);

        // ---------- the street ----------

        /// <summary>Traffic far below: a low rumble that swells and fades.</summary>
        public static AudioClip Traffic => Get("traffic", 12f, (t, r) =>
        {
            float brown = Lp(ref _lp1, N(r), 0.012f) * 6f;
            float swell = 0.55f + 0.45f * Mathf.PerlinNoise(t * 0.35f, 2f);
            float tyres = (Lp(ref _lp2, N(r), 0.2f) - Lp(ref _lp3, N(r), 0.05f)) * 0.25f * Mathf.PerlinNoise(t * 0.6f, 8f);
            return (brown * swell + tyres) * 0.4f * LoopEnv(t, 12f);
        }, 23);

        public static AudioClip CarPass => Get("carpass", 4f, (t, r) =>
        {
            float env = Mathf.Exp(-Mathf.Pow((t - 2f) / 0.8f, 2));
            float a = Mathf.Lerp(0.03f, 0.12f, env);
            float noise = Lp(ref _lp1, N(r), a) * 3f;
            float engine = Sin(Mathf.Lerp(95, 70, t / 4f), t) * 0.25f;
            return (noise + engine) * env * 0.55f;
        }, 29);

        public static AudioClip Horn => Get("horn", 0.7f, (t, r) =>
        {
            float sq = Mathf.Sign(Sin(415, t)) * 0.5f + Mathf.Sign(Sin(523, t)) * 0.5f;
            _lp1 += (sq - _lp1) * 0.08f;
            float env = Mathf.Clamp01(t / 0.02f) * (t < 0.25f || (t > 0.33f && t < 0.62f) ? 1 : 0);
            return _lp1 * env * 0.3f;
        });

        public static AudioClip Siren => Get("siren", 7f, (t, r) =>
        {
            float f = 720 + 330 * Mathf.Sin(t * Mathf.PI * 2 * 0.28f);
            _lp2 += 2 * Mathf.PI * f / Rate;
            float env = Mathf.Sin(Mathf.PI * t / 7f);
            return (Mathf.Sin(_lp2) + 0.3f * Mathf.Sin(_lp2 * 2)) * env * 0.25f;
        });

        public static AudioClip Birds => Get("birds", 1.4f, (t, r) =>
        {
            float s = 0;
            foreach (var (start, f0) in new[] { (0.0f, 3800f), (0.18f, 4300f), (0.55f, 3600f), (0.7f, 4600f), (0.85f, 4100f) })
            {
                float lt = t - start;
                if (lt < 0 || lt > 0.09f) continue;
                s += Sin(f0 + 2500 * lt / 0.09f, lt) * Mathf.Sin(Mathf.PI * lt / 0.09f);
            }
            return s * 0.18f;
        });

        public static AudioClip Voices => Get("voices", 3f, (t, r) =>
        {
            float x = Lp(ref _lp1, N(r), 0.18f) - Lp(ref _lp2, N(r), 0.03f);
            float syll = Mathf.Clamp01(Mathf.Sin(t * Mathf.PI * 5.3f) * 0.8f + Mathf.PerlinNoise(t * 3, 1) * 0.6f - 0.2f);
            return x * syll * Mathf.Sin(Mathf.PI * t / 3f) * 0.5f;
        }, 31);

        public static AudioClip DogBark => Get("bark", 0.9f, (t, r) =>
        {
            float s = 0;
            foreach (var start in new[] { 0f, 0.42f })
            {
                float lt = t - start;
                if (lt < 0 || lt > 0.2f) continue;
                float f = 380 - lt * 700;
                s += (Mathf.Sign(Sin(f, lt)) * 0.4f + N(r) * 0.3f) * Mathf.Sin(Mathf.PI * lt / 0.2f);
            }
            _lp1 += (s - _lp1) * 0.15f;
            return _lp1 * 0.5f;
        }, 37);

        // ---------- playing ----------

        public static AudioSource At(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float maxDistance = 8f)
        {
            if (clip == null) return null;
            var go = new GameObject("Sound " + clip.name);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 0.4f;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0;
            s.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.3f);
            return s;
        }

        /// <summary>A looping source on an object (call .Play / .Stop, or set volume).</summary>
        public static AudioSource Loop(GameObject owner, AudioClip clip, float volume, float maxDistance = 6f, bool spatial = true)
        {
            var s = owner.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = volume;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 0.5f;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0;
            s.playOnAwake = false;
            return s;
        }
    }
}
