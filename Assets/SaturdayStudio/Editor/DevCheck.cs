using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SaturdayStudio.EditorTools
{
    /// <summary>
    /// Developer self-test, started by creating the file Temp/devcheck.request (holding an output folder) in an open Editor:
    /// plays the apartment, presses ADHD → Severe → Start on the menu, checks the brush, the towel, the clothes
    /// and the EXIT sign, saves stills and logs "[DevCheck]" lines, then leaves Play mode. Changes nothing in the scene.
    /// </summary>
    [InitializeOnLoad]
    public static class DevCheck
    {
        private const string Request = "Temp/devcheck.request";
        private const string Key = "SaturdayStudio.DevCheck";
        private static int _step;
        private static double _at;

        static DevCheck() => EditorApplication.update += Tick;

        private static void Log(string s) => Debug.Log("[DevCheck] " + s);

        private static bool Wait(double seconds)
        {
            double now = EditorApplication.timeSinceStartup;
            if (_at == 0) _at = now;
            if (now - _at < seconds) return false;
            _at = 0;
            return true;
        }

        private static MenuButton Button(string label) =>
            Object.FindObjectsByType<MenuButton>().FirstOrDefault(b => b.Label != null && b.Label.StartsWith(label));

        private static void Tick()
        {
            if (!EditorApplication.isPlaying && File.Exists(Request))
            {
                var dir = File.ReadAllText(Request).Trim();
                File.Delete(Request);
                Directory.CreateDirectory(dir);
                SessionState.SetString(Key, dir);
                _step = 0;
                _at = 0;
                if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path != "Assets/SaturdayStudio/Scenes/SaturdayStudio_Apartment.unity")
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/SaturdayStudio/Scenes/SaturdayStudio_Apartment.unity");
                Log("start");
                EditorApplication.EnterPlaymode();
                return;
            }
            var outDir = SessionState.GetString(Key, "");
            if (outDir == "" || !EditorApplication.isPlaying) return;

            switch (_step)
            {
                case 0:
                    if (!Wait(4)) return;
                    Shot(outDir, "c01_menu", StartMenu.IntroCenter + new Vector3(0, 1.45f, 0.05f), StartMenu.IntroCenter + new Vector3(0, 1.33f, 1f), 55);
                    Button("VS1")?.Activate();
                    _step++;
                    return;
                case 1:
                    if (!Wait(0.7)) return;
                    Button("Severe")?.Activate();
                    _step++;
                    return;
                case 2:
                    if (!Wait(0.7)) return;
                    Shot(outDir, "c02_menu_chosen", StartMenu.IntroCenter + new Vector3(0, 1.45f, 0.05f), StartMenu.IntroCenter + new Vector3(0, 1.33f, 1f), 55);
                    var start = Button("Start");
                    Log("start button label: " + start?.Label);
                    start?.Activate();
                    _step++;
                    return;
                case 3:
                    if (!Wait(3)) return;
                    Log($"after Start: mind={MindState.Current} level={MindState.CurrentLevel} running={MindState.Instance?.Running}");
                    foreach (var v in new[] { "intr_die", "intr_dirty", "wash_notclean", "breathe" })
                        Log($"voice {v}: clip={(Resources.Load<AudioClip>("Voices/" + v) != null)}");
                    Log("voice plays: " + Voice.Say("breathe", 0.01f, true));
                    // brush: standing on its head?
                    var fc = FloorChore.Instance;
                    if (fc != null && fc.Brush != null)
                    {
                        var b = fc.Brush.transform;
                        Log($"brush top={b.position} up={b.up} kinematic={fc.Brush.isKinematic}");
                        var head = b.TransformPoint(new Vector3(0, -1.12f, 0));
                        var look = head + Vector3.up * 0.55f;
                        Shot(outDir, "c03_brush", look + new Vector3(1.3f, 0.6f, 0.9f), look, 55);
                    }
                    var towel = GameObject.Find("Towel (on a chair)");
                    if (towel != null)
                    {
                        var p = towel.transform.position;
                        Log("towel at " + p);
                        Shot(outDir, "c04_towel_chair", p + new Vector3(0.9f, 0.8f, 0.7f), p, 55);
                    }
                    var garments = Object.FindObjectsByType<Garment>();
                    if (garments.Length > 0)
                    {
                        var g = garments[0].transform.position;
                        Shot(outDir, "c05_clothes", g + new Vector3(0.35f, 0.55f, 0.25f), g, 50);
                    }
                    var sign = GameObject.Find("Exit Sign (back to the menu)");
                    if (sign != null)
                    {
                        var s = sign.transform;
                        Log($"exit sign at {s.position} facing {-s.forward}");
                        Shot(outDir, "c06_exit_sign", s.position - s.forward * 1.6f + Vector3.down * 0.15f, s.position + Vector3.down * 0.25f, 60);
                    }
                    else Log("NO exit sign");
                    // scrub test: put the brush head on a stain
                    if (fc != null && fc.Brush != null && fc.Stains.Count > 0)
                    {
                        var st = fc.Stains[0].position;
                        fc.Brush.position = st + Vector3.up * 1.175f;
                        fc.Brush.transform.position = fc.Brush.position;
                        Log($"scrub test: stains clean before={fc.Cleaned}");
                    }
                    _step++;
                    return;
                case 4:
                    if (!Wait(5)) return;
                    if (FloorChore.Instance != null) Log($"scrub test: stains clean after={FloorChore.Instance.Cleaned}");
                    var exit = Object.FindObjectsByType<MenuButton>().FirstOrDefault(m => m.Label == "Exit");
                    Log("pressing EXIT: " + (exit != null));
                    exit?.Activate();
                    _step++;
                    return;
                case 5:
                    if (!Wait(4)) return;
                    var cam = Camera.main;
                    Log($"after EXIT: mind={MindState.Current} camera={(cam != null ? cam.transform.position.ToString() : "none")} introCenter={StartMenu.IntroCenter}");
                    _step++;
                    return;
                default:
                    SessionState.EraseString(Key);
                    Log("done");
                    EditorApplication.ExitPlaymode();
                    return;
            }
        }

        private static void Shot(string dir, string name, Vector3 from, Vector3 at, float fov)
        {
            var go = new GameObject("DevCheck Camera");
            var cam = go.AddComponent<Camera>();
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            go.transform.position = from;
            go.transform.LookAt(at);
            const int W = 1280, H = 720;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }
}
