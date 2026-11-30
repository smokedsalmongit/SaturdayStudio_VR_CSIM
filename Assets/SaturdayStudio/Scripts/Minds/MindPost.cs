using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SaturdayStudio
{
    /// <summary>
    /// What the mind does to vision: VS1 zone-outs blur and grey the room; VS2 anxiety narrows the view
    /// (vignette), tinted brown while the hands feel contaminated.
    /// Uses a URP global Volume; the profile asset in Resources keeps these effects in the Quest build.
    /// </summary>
    public class MindPost : MonoBehaviour
    {
        public static MindPost Instance { get; private set; }

        /// <summary>0 = present, 1 = fully zoned out.</summary>
        public float ZoneOut;
        /// <summary>0..1, how narrow the vision is.</summary>
        public float Narrow;
        /// <summary>0..1, brown tint of the vignette while the hands feel dirty.</summary>
        public float Dirt;
        /// <summary>0..1 fade to black (between the introduction and the apartment).</summary>
        public float Fade;
        /// <summary>VS1 phone: 0..1, everything blurs and greys except what is at <see cref="FocusDistance"/> (the phone).</summary>
        public float PhoneFocus;
        public float FocusDistance = 1f;
        /// <summary>VS2 panic: 0..1, a pulsing tunnel, colour fringes and grain; <see cref="Beat"/> kicks the pulse on each heartbeat.</summary>
        public float Panic;

        private float _beat, _phoneShown, _panicShown;

        /// <summary>One heartbeat: the vision pulses with it.</summary>
        public void Beat(float strength) => _beat = Mathf.Max(_beat, strength);

        private ColorAdjustments _color;
        private Vignette _vignette;
        private DepthOfField _dof;
        private ChromaticAberration _chroma;
        private FilmGrain _grain;
        private float _zoneShown, _narrowShown, _dirtShown;

        private void Awake()
        {
            Instance = this;
            // a fresh runtime profile (the asset in Resources only makes sure URP keeps these effects in the build)
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _color = Get<ColorAdjustments>(profile);
            _vignette = Get<Vignette>(profile);
            _dof = Get<DepthOfField>(profile);
            _chroma = Get<ChromaticAberration>(profile);
            _grain = Get<FilmGrain>(profile);
            _grain.type.Override(FilmGrainLookup.Medium3);
            _dof.mode.Override(DepthOfFieldMode.Gaussian);
            _dof.gaussianMaxRadius.Override(1.5f);
            _dof.highQualitySampling.Override(false);
            // turning post-processing on for the camera also wakes up the scene's old bloom, which makes the room hazy
            Get<Bloom>(profile).intensity.Override(0f);
            _vignette.smoothness.Override(0.75f);
            _vignette.rounded.Override(true);

            var vol = gameObject.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 50;
            vol.sharedProfile = profile;
            Apply();
        }

        private static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c)) c = p.Add<T>(true);
            c.active = true;
            return c;
        }

        private void LateUpdate()
        {
            float k = 1 - Mathf.Exp(-Time.deltaTime * 2.5f);
            // drifting away is gradual, snapping back is quick
            _zoneShown = Mathf.Lerp(_zoneShown, ZoneOut, ZoneOut > _zoneShown ? k : 1 - Mathf.Exp(-Time.deltaTime * 7f));
            _narrowShown = Mathf.Lerp(_narrowShown, Narrow, k);
            _dirtShown = Mathf.Lerp(_dirtShown, Dirt, k);
            _phoneShown = Mathf.Lerp(_phoneShown, PhoneFocus, 1 - Mathf.Exp(-Time.deltaTime * (PhoneFocus > _phoneShown ? 4f : 3f)));
            _panicShown = Mathf.Lerp(_panicShown, Panic, k);
            _beat = Mathf.MoveTowards(_beat, 0, Time.deltaTime * 3.5f);

            // post-processing only while an effect is showing: the normal view stays crisp (and the Quest stays fast)
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                bool need = _zoneShown > 0.02f || _narrowShown > 0.02f || Fade > 0.001f || _phoneShown > 0.02f || _panicShown > 0.02f;
                if (data != null && data.renderPostProcessing != need) data.renderPostProcessing = need;
            }
            Apply();
        }

        private void Apply()
        {
            float z = _zoneShown, ph = _phoneShown, pa = _panicShown;
            _color.saturation.Override(Mathf.Lerp(0, -85, Mathf.Max(z, ph * 0.75f)) - pa * 25f);
            _color.postExposure.Override(Mathf.Lerp(0, -0.35f, z) - ph * 0.25f);
            _color.contrast.Override(pa * 18f);
            var tint = Color.Lerp(Color.white, new Color(1f, 0.86f, 0.84f), pa * 0.7f); // the room turns a little red and harsh
            _color.colorFilter.Override(Color.Lerp(tint, Color.black, Fade));

            // phone: a thin plane of focus on the phone (bokeh); zone-out: everything beyond arm's length smears (gaussian)
            if (ph > 0.03f)
            {
                _dof.active = true;
                _dof.mode.Override(DepthOfFieldMode.Bokeh);
                _dof.focusDistance.Override(Mathf.Max(0.2f, FocusDistance));
                _dof.focalLength.Override(Mathf.Lerp(20f, 120f, ph));
                _dof.aperture.Override(Mathf.Lerp(16f, 2.2f, ph));
            }
            else
            {
                _dof.active = z > 0.03f;
                _dof.mode.Override(DepthOfFieldMode.Gaussian);
                _dof.gaussianStart.Override(Mathf.Lerp(20f, 0.2f, z));
                _dof.gaussianEnd.Override(Mathf.Lerp(30f, 1.8f, z));
            }

            float pulse = _beat * (0.12f + 0.25f * pa);
            _vignette.intensity.Override(Mathf.Min(0.72f, Mathf.Max(_narrowShown * 0.55f, z * 0.3f, ph * 0.45f) + pulse));
            _vignette.color.Override(Color.Lerp(Color.Lerp(Color.black, new Color(0.32f, 0.22f, 0.1f), _dirtShown), new Color(0.25f, 0.02f, 0.02f), pa * 0.6f));
            _chroma.intensity.Override(Mathf.Clamp01(pa * 0.6f + _beat * pa * 0.4f));
            _grain.intensity.Override(pa * 0.55f);
        }
    }
}
