using System.Collections;
using TMPro;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// Keeps the apartment free of written text: the TV is the only screen with words on it
    /// (the to-do list while playing, the results at the end). Every other label in the scene
    /// (the wall note, the washer display, old signs) is hidden at start.
    /// The inner voice is heard as whispers, and the time is on the clock on the TV.
    /// <see cref="Say"/> and <see cref="Status"/> are kept as no-ops so the behaviours stay simple to read.
    /// </summary>
    public class MindHud : MonoBehaviour
    {
        public static MindHud Instance { get; private set; }

        /// <summary>Roots whose text is allowed: the TV, and the start menu / result page in the separate intro room.</summary>
        private static readonly string[] Allowed = { "TV Screen", "Start Menu", "Result Page" };

        private void Awake() => Instance = this;

        private IEnumerator Start()
        {
            yield return null; // after every Start() has built its objects
            HideStrayText();
        }

        public static void HideStrayText()
        {
            foreach (var t in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include))
            {
                if (IsAllowed(t.transform)) continue;
                t.enabled = false;
                var r = t.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }
        }

        private static bool IsAllowed(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                foreach (var a in Allowed)
                    if (p.name == a) return true;
            return false;
        }

        /// <summary>Inner-voice line. Not shown as text (no pop-ups); kept for readability of the behaviour code.</summary>
        public static void Say(string line, float seconds = 3.5f) { }

        /// <summary>Hint line. Not shown as text (no pop-ups).</summary>
        public static void Status(string line) { }
    }
}
