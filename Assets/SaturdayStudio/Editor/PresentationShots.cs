using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SaturdayStudio.EditorTools
{
    /// <summary>
    /// Presentation helper: plays the apartment scene and saves 1920×1080 stills of the key moments of both minds
    /// (environment, start menu, ADHD zone-out and phone, OCD dirty hands, panic and washing, result pages).
    /// The moments are staged (effects switched on directly), and the result-page numbers are example values.
    /// Unity -batchmode -projectPath . -executeMethod SaturdayStudio.EditorTools.PresentationShots.Run -shotsDir /some/folder
    /// </summary>
    public static class PresentationShots
    {
        private const string Key = "SaturdayStudio.PresentationShots";
        private const int W = 1920, H = 1080;
        private static int _step;
        private static double _at;
        private static string _dir;

        public static void Run()
        {
            var args = System.Environment.GetCommandLineArgs();
            string dir = Path.Combine(Application.dataPath, "../Temp/PresentationShots");
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shotsDir") dir = args[i + 1];
            Directory.CreateDirectory(dir);
            SessionState.SetString(Key, dir);
            EditorSceneManager.OpenScene("Assets/SaturdayStudio/Scenes/SaturdayStudio_Apartment.unity");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Hook() => EditorApplication.update += Tick;

        private static bool Wait(double seconds)
        {
            double now = EditorApplication.timeSinceStartup;
            if (_at == 0) _at = now;
            if (now - _at < seconds) return false;
            _at = 0;
            return true;
        }

        private static void Tick()
        {
            _dir = SessionState.GetString(Key, "");
            if (_dir == "" || !EditorApplication.isPlaying) return;
            var ms = MindState.Instance;
            var post = MindPost.Instance;
            var hands = VirtualHands.Instance;

            switch (_step)
            {
                case 0:
                    if (!Wait(5)) return;
                    Shot("s01_intro_menu", StartMenu.IntroCenter + new Vector3(0, 1.45f, 0.05f), StartMenu.IntroCenter + new Vector3(0.0f, 1.33f, 1.0f), 55);
                    Shot("s02_living_overview", new Vector3(2.4f, 2.1f, -6.6f), new Vector3(0.2f, 0.5f, -3.5f), 70);
                    Shot("s03_kitchen_counter", new Vector3(1.3f, 1.6f, 0.2f), new Vector3(2.45f, 0.9f, -0.6f));
                    Shot("s04_coffee_table_mess", new Vector3(1.9f, 1.4f, -4.3f), new Vector3(0.95f, 0.38f, -5.2f));
                    Shot("s05_sink_rack_washer", new Vector3(1.0f, 1.6f, -1.6f), new Vector3(2.4f, 0.8f, -1.6f), 70);
                    Shot("s06_bed", new Vector3(-1.4f, 1.7f, -5.05f), new Vector3(-3.0f, 0.5f, -5.05f), 70);
                    Shot("s07_balcony_rack", new Vector3(1.1f, 1.6f, -6.0f), new Vector3(0.3f, 0.6f, -8.25f), 70);
                    Shot("s08_washer_basket", new Vector3(1.6f, 1.5f, -3.4f), new Vector3(2.3f, 0.3f, -2.4f));
                    ms.Choose(Mind.ADHD, Level.Moderate);
                    PlayerRig.ToApartment();
                    _step = 1;
                    return;

                case 1: // ADHD: TV, then a zone-out
                    if (!Wait(3)) return;
                    Enable<AdhdBehaviours>(false);
                    TvShot("s10_adhd_tv");
                    View(new Vector3(1.9f, 0, -4.3f), new Vector3(0.95f, 0.38f, -5.2f));
                    post.ZoneOut = 1f;
                    _step = 2;
                    return;

                case 2:
                    if (!Wait(4)) return;
                    View(new Vector3(1.9f, 0, -4.3f), new Vector3(0.95f, 0.38f, -5.2f));
                    Render(Camera.main, "s11_adhd_zoneout_view");
                    post.ZoneOut = 0f;
                    _step = 3;
                    return;

                case 3: // the phone rings: everything blurs except the phone
                {
                    if (!Wait(2)) return;
                    var phone = Phone();
                    if (phone != null)
                    {
                        Debug.Log("[PresentationShots] phone at " + phone.position);
                        View(PhoneFeet(phone), phone.position);
                        PhoneScreen.On(phone).Mode = PhoneScreen.State.Ringing;
                        post.PhoneFocus = 1f;
                        post.FocusDistance = Vector3.Distance(Camera.main.transform.position, phone.position);
                    }
                    _step = 4;
                    return;
                }

                case 4:
                {
                    if (!Wait(3)) return;
                    var phone = Phone();
                    if (phone != null)
                    {
                        View(PhoneFeet(phone), phone.position);
                        post.FocusDistance = Vector3.Distance(Camera.main.transform.position, phone.position);
                    }
                    Render(Camera.main, "s12_adhd_phone_rings_view");
                    // picked up: scrolling the feed, 15-30 minutes gone
                    if (phone != null)
                    {
                        phone.isKinematic = true;
                        PhoneScreen.On(phone).Mode = PhoneScreen.State.Feed;
                    }
                    post.FocusDistance = 0.34f;
                    _step = 5;
                    return;
                }

                case 5:
                {
                    if (!Wait(2)) return;
                    var phone = Phone();
                    var head = Camera.main.transform;
                    head.localRotation = Quaternion.Euler(10, 0, 0);
                    if (phone != null)
                        phone.transform.SetPositionAndRotation(head.position + head.forward * 0.33f - head.up * 0.07f, Quaternion.LookRotation(head.up, -head.forward));
                    Render(Camera.main, "s13_adhd_phone_feed_view");
                    post.PhoneFocus = 0;
                    StageProgress(ms, adhd: true);
                    _step = 6;
                    return;
                }

                case 6: // end of the ADHD morning (example numbers)
                {
                    if (!Wait(2)) return;
                    var log = ms.Log;
                    log.PhonePickups = 2; log.PhoneMinutes = 47;
                    log.ZoneOuts = 6; log.ZoneOutMinutes = 24;
                    log.TaskPulls = 4; log.Rewashes = 1; log.Broken = 1;
                    ms.AddMinutes(MindState.DayMinutes);
                    ms.EndDay();
                    _step = 7;
                    return;
                }

                case 7:
                    if (!Wait(2.5)) return;
                    TvShot("s14_adhd_result_tv");
                    _step = 8;
                    return;

                case 8:
                    if (!Wait(8)) return;
                    Shot("s15_adhd_result_intro", StartMenu.IntroCenter + new Vector3(0.3f, 1.5f, -1.0f), StartMenu.IntroCenter + new Vector3(0.35f, 1.35f, 0.9f), 62);
                    MindState.LiveAgain(Mind.OCD, Level.Moderate);
                    _step = 9;
                    return;

                case 9: // OCD morning
                    if (!Wait(5) || MindState.Current != Mind.OCD) return;
                    TvShot("s20_ocd_tv");
                    // smudges on what dirty hands touched
                    var smudge = typeof(OcdBehaviours).GetMethod("Smudge", BindingFlags.NonPublic | BindingFlags.Instance);
                    var ocd = Object.FindAnyObjectByType<OcdBehaviours>();
                    var table = new Vector3(0.95f, 0.38f, -5.2f);
                    foreach (var d in Object.FindObjectsByType<Dish>().OrderBy(d => Vector3.Distance(d.transform.position, table)).Take(6))
                    {
                        var rb = d.GetComponent<Rigidbody>();
                        if (rb != null && smudge != null && ocd != null) { smudge.Invoke(ocd, new object[] { rb }); smudge.Invoke(ocd, new object[] { rb }); }
                    }
                    if (hands != null) hands.Dirt = 1f;
                    ms.Anxiety = 30f;
                    _step = 10;
                    return;

                case 10:
                    if (!Wait(3)) return;
                    Shot("s21_ocd_smudged_dishes", new Vector3(1.75f, 1.2f, -4.45f), new Vector3(0.95f, 0.38f, -5.2f));
                    View(new Vector3(1.9f, 0, -4.3f), new Vector3(0.95f, 0.38f, -5.2f), 28);
                    Render(Camera.main, "s22_ocd_dirty_hands_view");
                    ms.Anxiety = 98f;
                    _step = 11;
                    return;

                case 11:
                    if (!Wait(4)) return;
                    post.Beat(1f);
                    View(new Vector3(1.9f, 0, -4.3f), new Vector3(0.95f, 0.38f, -5.2f), 20);
                    Render(Camera.main, "s23_ocd_panic_view");
                    // the wash ritual at the tap: soap, scrub, rinse, and again
                    Enable<OcdBehaviours>(false);
                    post.Panic = 0.25f; post.Narrow = 0.4f; post.Dirt = 0.6f;
                    if (hands != null) { hands.Dirt = 0.45f; hands.Foam = 0.9f; hands.Wet = 1f; hands.Raw = 0.45f; }
                    SinkZone.ShowWater(60f);
                    _step = 12;
                    return;

                case 12:
                    if (!Wait(4)) return;
                    if (hands != null) hands.Foam = 0.9f;
                    SinkZone.ShowWater(30f);
                    var tap = SinkZone.TapPosition;
                    View(new Vector3(tap.x - 0.55f, 0, tap.z), tap + new Vector3(0, -0.2f, 0));
                    var camT = Camera.main.transform;
                    var fwd = Vector3.ProjectOnPlane(camT.forward, Vector3.up).normalized;
                    var side = Vector3.Cross(Vector3.up, fwd);
                    foreach (var (n, sgn) in new[] { ("Left Hand", -1f), ("Right Hand", 1f) })
                    {
                        var h = GameObject.Find(n);
                        if (h == null) continue;
                        h.transform.position = tap + new Vector3(0, -0.17f, 0) - fwd * 0.17f + side * (0.045f * sgn);
                        h.transform.rotation = Quaternion.LookRotation((fwd + Vector3.down * 0.35f).normalized, Vector3.up) * Quaternion.Euler(0, 0, -50f * sgn);
                    }
                    Debug.Log("[PresentationShots] tap at " + tap);
                    Render(Camera.main, "s24_ocd_washing_view");
                    Shot("s25_tap_water", new Vector3(2.05f, 1.3f, -0.95f), new Vector3(2.52f, 0.95f, -1.267f));
                    var plate = Object.FindObjectsByType<Breakable>().FirstOrDefault();
                    if (plate != null) plate.Break(new Vector3(1.4f, 0.02f, -4.2f));
                    post.Panic = 0; post.Narrow = 0; post.Dirt = 0;
                    _step = 13;
                    return;

                case 13:
                    if (!Wait(4)) return;
                    Shot("s26_broken_plate", new Vector3(1.9f, 1.2f, -3.6f), new Vector3(1.4f, 0.0f, -4.2f));
                    StageProgress(ms, adhd: false);
                    var l = ms.Log;
                    l.HandWashes = 5; l.WashMinutes = 33;
                    l.Checks = 9; l.CheckMinutes = 27;
                    l.Aligns = 4; l.AlignMinutes = 11;
                    l.PanicAttacks = 3; l.ExtraDishWashes = 4; l.Resists = 2; l.Broken = 1;
                    Enable<OcdBehaviours>(true);
                    ms.AddMinutes(MindState.DayMinutes);
                    ms.EndDay();
                    _step = 14;
                    return;

                case 14:
                    if (!Wait(2.5)) return;
                    TvShot("s27_ocd_result_tv");
                    _step = 15;
                    return;

                case 15:
                    if (!Wait(8)) return;
                    Shot("s28_ocd_result_intro", StartMenu.IntroCenter + new Vector3(0.3f, 1.5f, -1.0f), StartMenu.IntroCenter + new Vector3(0.35f, 1.35f, 0.9f), 62);
                    Shot("s29_result_page_close", StartMenu.IntroCenter + new Vector3(-0.1f, 1.5f, 0.15f), StartMenu.IntroCenter + new Vector3(-0.3f, 1.5f, 1.2f), 55);
                    SessionState.EraseString(Key);
                    EditorApplication.Exit(0);
                    return;
            }
        }

        /// <summary>Some chores done, so the result page has something to show.</summary>
        private static void StageProgress(MindState ms, bool adhd)
        {
            var rack = Object.FindAnyObjectByType<DishRack>();
            int n = 0, limit = adhd ? 5 : 3;
            foreach (var d in Object.FindObjectsByType<Dish>())
            {
                if (n++ >= limit) break;
                d.Clean();
                if (rack != null) rack.TryRack(d);
            }
            var dry = Object.FindAnyObjectByType<DryingRack>();
            int h = 0;
            foreach (var g in Object.FindObjectsByType<Garment>())
            {
                if (!adhd) break;
                g.SetState(Garment.State.Wet);
                if (h++ < 2 && dry != null) dry.TryHang(g);
            }
            ChoreBoard.Changed();
        }

        private static Vector3 PhoneFeet(Rigidbody phone)
        {
            var away = new Vector3(1.9f, 0, -4.4f) - new Vector3(phone.position.x, 0, phone.position.z);
            if (away.sqrMagnitude < 0.01f) away = Vector3.right;
            return new Vector3(phone.position.x, 0, phone.position.z) + away.normalized * 0.95f;
        }

        private static void TvShot(string name)
        {
            var tv = GameObject.Find("TV Screen");
            if (tv == null) { Debug.LogWarning("[PresentationShots] no TV Screen"); return; }
            var t = tv.transform;
            var dir = t.forward;
            if (Vector3.Dot(dir, new Vector3(1.6f, 1.6f, -5.0f) - t.position) < 0) dir = -dir;
            Debug.Log("[PresentationShots] TV at " + t.position + " facing " + dir);
            Shot(name, t.position + dir * 1.05f + Vector3.up * 0.05f, t.position, 55);
        }

        private static Rigidbody Phone()
        {
            var go = GameObject.Find("[Grab] Phone");
            return go != null ? go.GetComponent<Rigidbody>() : null;
        }

        private static void Enable<T>(bool on) where T : MonoBehaviour
        {
            var c = Object.FindAnyObjectByType<T>();
            if (c != null) c.enabled = on;
        }

        /// <summary>Player's own view: stand at <paramref name="feet"/> and look at <paramref name="target"/> (optionally steeper).</summary>
        private static void View(Vector3 feet, Vector3 target, float extraPitch = 0)
        {
            var flat = target - feet;
            flat.y = 0;
            PlayerRig.TeleportTo(feet, Quaternion.LookRotation(flat).eulerAngles.y);
            var cam = Camera.main.transform;
            cam.LookAt(target);
            if (extraPitch != 0) cam.rotation = Quaternion.AngleAxis(extraPitch, cam.right) * cam.rotation;
        }

        private static void Shot(string name, Vector3 from, Vector3 at, float fov = 60)
        {
            var hidden = new List<GameObject>();
            foreach (var n in new[] { "Left Hand", "Right Hand" })
            {
                var h = GameObject.Find(n);
                if (h != null) { h.SetActive(false); hidden.Add(h); }
            }
            ShotRaw(name, from, at, fov);
            foreach (var h in hidden) h.SetActive(true);
        }

        private static void ShotRaw(string name, Vector3 from, Vector3 at, float fov)
        {
            var go = new GameObject("Presentation Camera");
            var cam = go.AddComponent<Camera>();
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            go.transform.position = from;
            go.transform.LookAt(at);
            Render(cam, name);
            Object.DestroyImmediate(go);
        }

        private static void Render(Camera cam, string name)
        {
            if (cam == null) { Debug.LogWarning("[PresentationShots] no camera for " + name); return; }
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            var prev = cam.targetTexture;
            float prevAspect = cam.aspect;
            cam.targetTexture = rt;
            cam.aspect = (float)W / H;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = prev;
            cam.aspect = prevAspect;
            cam.ResetAspect();
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log("[PresentationShots] saved " + name);
        }
    }
}
