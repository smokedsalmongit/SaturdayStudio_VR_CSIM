using System.Collections;
using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SaturdayStudio
{
    /// <summary>
    /// A lit EXIT sign on the front door. Use it (VR: point the ray and press the trigger, or hold a hand on it;
    /// desktop: aim + E) to leave the apartment and go back to the start menu, to switch mind or level.
    /// Also tidies a few things in the apartment at runtime (the towel on the dining chair).
    /// </summary>
    public class ApartmentExit : MonoBehaviour
    {
        private static readonly Color SignGreen = new Color(0.03f, 0.32f, 0.14f);
        private bool _leaving;

        private void Start()
        {
            FixChairTowel();
            if (FindAnyObjectByType<ChoreBoard>() == null) return;
            BuildSign();
        }

        // ---------- the exit sign ----------

        private void BuildSign()
        {
            var spot = Spots.Pos("Front Door", new Vector3(-1.75f, 1.0f, -2.4f));
            var spawn = GameObject.Find("Player Spawn");
            var inside = spawn != null ? spawn.transform.position : new Vector3(0.5f, 0f, -3f);

            // find the room side of the door: shoot from inside the room towards the door spot
            var toDoor = spot - inside;
            toDoor.y = 0;
            toDoor = toDoor.sqrMagnitude > 0.01f ? toDoor.normalized : Vector3.forward;
            var origin = new Vector3(spot.x, 1.55f, spot.z) - toDoor * 1.0f;
            var pos = new Vector3(spot.x, 1.55f, spot.z) - toDoor * 0.02f;
            var normal = -toDoor;
            float nearest = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(origin, toDoor, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null || hit.distance >= nearest) continue;
                nearest = hit.distance;
                normal = hit.normal;
                normal.y = 0;
                normal = normal.sqrMagnitude > 0.01f ? normal.normalized : -toDoor;
                pos = hit.point + normal * 0.012f;
            }
            var facing = Quaternion.LookRotation(-normal); // the sign's +z points into the door, its face to the room

            var root = new GameObject("Exit Sign (back to the menu)").transform;
            root.SetPositionAndRotation(pos, facing);

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Exit Button";
            board.transform.SetParent(root, false);
            board.transform.localScale = new Vector3(0.4f, 0.19f, 0.015f);
            var box = board.GetComponent<BoxCollider>();
            box.isTrigger = true;
            var r = board.GetComponent<Renderer>();
            var glowMat = Resources.Load<Material>("MindGlow");
            var mat = new Material(glowMat != null ? glowMat : r.sharedMaterial) { color = SignGreen };
            mat.EnableKeyword("_EMISSION");
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetColor("_EmissionColor", SignGreen * 0.5f); // lit, but dark enough for the white letters to read
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var surface = board.AddComponent<ColliderSurface>();
            surface.InjectCollider(box);
            board.AddComponent<RayInteractable>().InjectSurface(surface);
            var button = board.AddComponent<MenuButton>();
            button.Setup("Exit", Leave, r);
            button.SetColor(SignGreen);
            board.AddComponent<TaskClickable>().SetTarget(button);

            var t = new GameObject("Exit Text").AddComponent<TextMeshPro>();
            t.transform.SetParent(root, false);
            t.transform.localPosition = new Vector3(0, 0, -0.01f);
            t.rectTransform.sizeDelta = new Vector2(0.38f, 0.18f);
            t.fontSize = 0.8f;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = Color.white;
            t.fontMaterial.SetColor("_FaceColor", Color.white);
            t.text = "<b>EXIT</b>\n<size=32%>change mode · back to menu</size>";

        }

        private void Leave()
        {
            if (_leaving) return;
            StartCoroutine(LeaveRoutine());
        }

        private IEnumerator LeaveRoutine()
        {
            _leaving = true;
            Debug.Log("[Saturday Studio] Exit: back to the start menu");
            MindAudio.Play2D(MindAudio.Chime, 0.6f);
            var post = MindPost.Instance;
            for (float a = 0; a < 1; a += Time.unscaledDeltaTime / 0.6f)
            {
                if (post != null) post.Fade = a;
                yield return null;
            }
            if (post != null) post.Fade = 1;
            MindState.ExitToMenu();
        }

        // ---------- small tidy-ups in the asset apartment ----------

        /// <summary>
        /// The "towel on a chair" was a stiff slab stuck upright in the dining chair, under the table edge, and
        /// read as a bug, so it is taken out (the rest of the mess stays).
        /// </summary>
        private static void FixChairTowel()
        {
            var towel = GameObject.Find("Towel (on a chair)");
            if (towel == null) return;
            foreach (var c in towel.GetComponentsInChildren<Collider>()) c.enabled = false;
            Destroy(towel);
        }
    }
}
