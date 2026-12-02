using System.Collections;
using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

namespace SaturdayStudio
{
    /// <summary>
    /// VS2 · OCD — "completion does not reliably produce relief".
    /// Contamination (dirty things leave the hands feeling dirty; it spreads to what you touch next),
    /// the relief loop (washing hands calms only briefly, the next touch triggers faster),
    /// checking (stove / front door / washer door; certainty fades after ~20 s),
    /// just right (crooked things pull at you; fixing sometimes "isn't quite right" again),
    /// resisting (hold B / F: anxiety peaks, then falls, and the next trigger is weaker),
    /// and dishes that "still don't feel clean". Anxiety drives the heartbeat and narrows the vision.
    /// </summary>
    public class OcdBehaviours : MonoBehaviour
    {
        private MindState _ms;
        private bool _active;

        private float _sensitivity = 1f;
        private bool _handsDirty;
        private float _calmUntil;

        private readonly List<Rigidbody> _grabbables = new List<Rigidbody>();
        private readonly HashSet<Rigidbody> _heldLastFrame = new HashSet<Rigidbody>();
        private readonly HashSet<Rigidbody> _smudged = new HashSet<Rigidbody>();

        private class Check
        {
            public string Name;
            public Vector3 Position;
            public GameObject GlowTarget;
            public Hotspot Hotspot;
            public string[] Doubts;
            public string Relief;
            public float CertainUntil;
            public bool Doubting;
            public bool Armed;      // a reason to doubt exists (you were near it, or used it)
            public float NextWhisper;
            public int Escalation;
        }

        private readonly List<Check> _checks = new List<Check>();
        private Check _stove, _door, _washerDoor;

        private class Crooked
        {
            public Rigidbody Body;
            public float AlignedYaw;
            public int Relapses;
            public bool Fixed;
        }

        private readonly List<Crooked> _crooked = new List<Crooked>();

        private bool _calming;
        private float _calmReadyAt;
        private float _resistTime;
        private bool _resisting;
        private float _bHeldFor, _nextBreatheVoice;
        private float _nextIntrusive;
        private int _lastIntrusive = -1, _washVoice;

        /// <summary>Intrusive thoughts, whispered into both ears (Resources/Voices).</summary>
        private static readonly (string clip, string text)[] Intrusive =
        {
            ("intr_die", "Someone will die if I don't clean."),
            ("intr_dirty", "Everything is dirty."),
            ("intr_alldirty", "It's all dirty. All of it."),
            ("intr_bad", "If I stop, something bad will happen."),
            ("intr_onme", "It's on everything. It's on me."),
            ("intr_fault", "It will be my fault."),
        };
        private float _nextBeat;
        private Hotspot _tap;

        private void Start()
        {
            _ms = MindState.Instance;
            MindState.MindChosen += OnChosen;
            WasherMachine.Started += OnWasherStarted;
            SinkZone.ExtraWashNeeded = d => _active && d.ExtraWashes > 0;
            Soundscape.StreetEvent += OnStreetSound;
            Breakable.Broke += OnBroke;
            Breakable.ShardCollected += OnShardCollected;
        }

        private void OnDestroy()
        {
            MindState.MindChosen -= OnChosen;
            WasherMachine.Started -= OnWasherStarted;
            SinkZone.ExtraWashDone -= OnExtraWash;
            SinkZone.ExtraWashNeeded = null;
            Soundscape.StreetEvent -= OnStreetSound;
            Breakable.Broke -= OnBroke;
            Breakable.ShardCollected -= OnShardCollected;
        }

        private void OnChosen(Mind m)
        {
            if (m != Mind.OCD) return;
            _active = true;
            _ms.Anxiety = 15f;
            _sensitivity = MindState.Intensity; // mild 0.5 · moderate 1 · severe 1.6

            foreach (var g in FindObjectsByType<Grabbable>())
            {
                var rb = g.GetComponent<Rigidbody>();
                if (rb != null) _grabbables.Add(rb);
            }

            // dishes never feel clean the first time
            int extra = MindState.CurrentLevel == Level.Mild ? 0 : MindState.CurrentLevel == Level.Severe ? 2 : 1;
            foreach (var d in FindObjectsByType<Dish>()) d.ExtraWashes = extra;
            SinkZone.ExtraWashDone += OnExtraWash;

            // wash hands under the tap
            _tap = Hotspot.Create("Wash Hands", SinkZone.TapPosition, 0.18f, "Wash your hands", "Washing your hands…", 0.6f,
                () => { if (!_washing) StartCoroutine(WashRitual()); }, () => _active && _ms.Running && !_washing);
            _breath = Sfx.Loop(gameObject, Sfx.PanicBreath, 0, 1, false);
            _ringing = Sfx.Loop(gameObject, Sfx.Ringing, 0, 1, false);
            _scrub = Sfx.Loop(gameObject, Sfx.Scrub, 0, 1, false);

            _stove = AddCheck("Stove", Spots.Pos("Stove", new Vector3(-1.9f, 0.86f, 1.9f)), Spots.Object("Stove", "Stove Top"),
                new[] { "Is the stove off?", "What if it's still on?", "Check it. Just once more.", "You didn't really look, did you?" },
                "It's off. …I think it's off.");
            _door = AddCheck("Front Door", Spots.Pos("Front Door", new Vector3(-1.75f, 1.0f, -2.4f)), Spots.Object("Front Door", "Door"),
                new[] { "Did I lock the front door?", "Anyone could walk in.", "Go and check the door." },
                "Locked. Definitely locked. …Definitely?");
            _washerDoor = AddCheck("Washer Door", Spots.Pos("Washer Door", new Vector3(-0.25f, 0.4f, 1.85f)), Spots.Object("Washer Door", "Washer Door Ring"),
                new[] { "Is the washer door really shut?", "What if it floods the kitchen?" },
                "Shut. It's shut.");

            // crooked things that pull at you
            foreach (var name in new[] { "[Grab] Pillow", "[Grab] Phone", "[Grab] Vase", "[Grab] Bottle" })
            {
                foreach (var rb in _grabbables)
                {
                    if (rb.name != name || _crooked.Exists(c => c.Body == rb)) continue;
                    float yaw = rb.rotation.eulerAngles.y;
                    float aligned = Mathf.Round(yaw / 90f) * 90f;
                    _crooked.Add(new Crooked { Body = rb, AlignedYaw = aligned });
                    rb.rotation = Quaternion.Euler(rb.rotation.eulerAngles.x, aligned + (Random.value < 0.5f ? -1 : 1) * Random.Range(14f, 22f), rb.rotation.eulerAngles.z);
                    if (name != "[Grab] Pillow") break; // both pillows, one of each other thing
                }
            }
            _calmUntil = Time.time + 8f;
        }

        private Check AddCheck(string name, Vector3 pos, GameObject glow, string[] doubts, string relief)
        {
            var c = new Check { Name = name, Position = pos, GlowTarget = glow, Doubts = doubts, Relief = relief };
            c.Hotspot = Hotspot.Create("Check " + name, pos, 0.22f, "Check the " + name.ToLower(), $"Checking the {name.ToLower()}…", 1.5f,
                () => DoCheck(c), () => _active && _ms.Running);
            _checks.Add(c);
            return c;
        }

        private void Update()
        {
            if (!_active || _ms == null || !_ms.Running)
            {
                if (MindPost.Instance != null && _active) MindPost.Instance.Narrow = 0;
                return;
            }

            float rise = 0;
            rise += UpdateContamination();
            rise += UpdateChecks();
            rise += UpdateCrooked();
            rise += UpdateAlert();
            rise += Breakable.Shards.Count > 0 ? 2.5f : 0f;
            IntrusiveThoughts();
            BreatheVoice();

            // the dirt fades from the hands while they are under the tap

            // calm down: B twice quickly (desktop F twice) starts a slow breath that lowers the anxiety
            if (MindInput.CalmDoubleTap() && !_calming && Time.time > _calmReadyAt) StartCoroutine(Calm());
            if (_calming) rise = 0;

            // resisting: hold B / F — anxiety peaks, then falls
            if (!_calming && MindInput.ResistHeld() && _ms.Anxiety > 12f)
            {
                _resisting = true;
                _resistTime += Time.deltaTime;
                float change = _resistTime < 3f ? 9f : -14f;
                _ms.Anxiety += change * Time.deltaTime;
                MindHud.Status(_resistTime < 3f ? "Resisting… it gets worse before it gets better" : "Resisting… let it be there. It's passing.");
                rise = 0;
            }
            else if (_resisting)
            {
                if (_resistTime > 4f)
                {
                    _ms.Log.Resists++;
                    _sensitivity = Mathf.Max(0.4f, _sensitivity * 0.8f);
                    MindHud.Say("It passed. It always passes.", 3f);
                    MindAudio.Play2D(MindAudio.Chime, 0.4f);
                    _calmUntil = Time.time + 6f;
                }
                _resisting = false;
                _resistTime = 0;
            }

            if (Time.time < _calmUntil) rise *= 0.2f;
            _ms.Anxiety += rise * _sensitivity * Time.deltaTime;
            _ms.Anxiety -= (rise > 0 || _resisting ? 0 : 1.2f) * Time.deltaTime;
            _ms.Anxiety = Mathf.Clamp(_ms.Anxiety, 5f, 100f);

            if (MindPost.Instance != null)
            {
                MindPost.Instance.Narrow = Mathf.InverseLerp(25f, 100f, _ms.Anxiety); // calm = clear view
                MindPost.Instance.Dirt = _handsDirty ? 1 : 0;
            }
            UpdatePanic();
            Heartbeat();

            if (_handsDirty && !_tap.InUse)
                MindHud.Status(MindInput.Desktop ? "Your hands feel dirty · tap: E to wash · hold F to resist" : "Your hands feel dirty · tap: wash · hold B to resist");
        }

        // ---------- contamination + relief loop ----------

        private float UpdateContamination()
        {
            foreach (var rb in _grabbables)
            {
                if (rb == null) continue;
                bool held = GrabState.IsHeld(rb);
                bool wasHeld = _heldLastFrame.Contains(rb);
                if (held && !wasHeld) OnTouched(rb);
                if (held) _heldLastFrame.Add(rb); else _heldLastFrame.Remove(rb);
            }
            if (!_handsDirty) return 0f;
            // it spreads: the grime creeps further over the hands the longer they stay dirty
            if (VirtualHands.Instance != null && !_washing) VirtualHands.Instance.Dirt += 0.012f * _sensitivity * Time.deltaTime;
            return 5.5f;
        }

        private void OnTouched(Rigidbody rb)
        {
            var dish = rb.GetComponent<Dish>();
            var garment = rb.GetComponent<Garment>();
            string n = rb.name;
            bool trash = n.Contains("Crumpled") || n.Contains("Can") || n.Contains("Sock") || n.Contains("Takeaway") || n.Contains("Chips");
            bool dirtyThing = (dish != null && dish.IsDirty) || (garment != null && garment.Current == Garment.State.Dirty) || _smudged.Contains(rb) || trash;
            if (dirtyThing)
            {
                if (VirtualHands.Instance != null) VirtualHands.Instance.Dirt += _smudged.Contains(rb) ? 0.3f : 0.45f;
                if (!_handsDirty)
                {
                    _handsDirty = true;
                    _nextIntrusive = Mathf.Min(_nextIntrusive, Time.time + 2.5f); // the thoughts come right after
                    _ms.Log.Contaminations++;
                    _ms.Anxiety += 12f * _sensitivity;
                    MindHud.Say(_smudged.Contains(rb) ? "I touched that with dirty hands before. Now it's on me again." : "It's on my hands now. I can feel it.", 3f);
                    MindInput.Buzz(0.3f, 0.15f, true, true);
                }
                return;
            }
            if (_handsDirty && !_smudged.Contains(rb))
            {
                Smudge(rb);
                _ms.Anxiety += 6f * _sensitivity;
                MindHud.Say("Now that's dirty too.", 2f);
            }
        }

        /// <summary>A small brown fingerprint on the object, so you can see where the "dirt" went.</summary>
        private void Smudge(Rigidbody rb)
        {
            _smudged.Add(rb);
            var r = rb.GetComponent<Renderer>();
            if (r == null) return;
            var b = r.bounds;
            var mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(mark.GetComponent<Collider>());
            mark.name = "Smudge";
            mark.transform.SetParent(rb.transform, true);
            mark.transform.position = b.center + Vector3.up * (b.extents.y * 0.95f);
            mark.transform.localScale = Vector3.one * 0.035f;
            mark.transform.localScale = new Vector3(0.035f / rb.transform.lossyScale.x, 0.008f / rb.transform.lossyScale.y, 0.03f / rb.transform.lossyScale.z);
            var m = new Material(r.sharedMaterial) { color = new Color(0.36f, 0.27f, 0.17f) };
            mark.GetComponent<Renderer>().sharedMaterial = m;
        }

        // ---------- the washing ritual ----------

        private bool _washing;
        private AudioSource _breath, _ringing, _scrub;
        private float _panicShown;
        private bool _inPanic;

        /// <summary>Are the hands (VR) or the player (desktop) still at the sink?</summary>
        private bool AtSink()
        {
            if (MindInput.Desktop) return Vector3.Distance(MindInput.FlatHead(), new Vector3(SinkZone.TapPosition.x, 0, SinkZone.TapPosition.z)) < 1.4f;
            return MindInput.HandNear(SinkZone.TapPosition, 0.3f);
        }

        /// <summary>
        /// Soap, scrub, rinse — and again, because it doesn't feel clean yet (mild 1 · moderate 2 · severe 3 rounds,
        /// one more after the third wash of the morning). Leave in the middle and the dirt comes back.
        /// Every full wash brings relief, makes the next trigger come faster, and leaves the skin redder.
        /// </summary>
        private IEnumerator WashRitual()
        {
            _washing = true;
            var hands = VirtualHands.Instance;
            int rounds = (MindState.CurrentLevel == Level.Mild ? 1 : MindState.CurrentLevel == Level.Severe ? 3 : 2) + (_ms.Log.HandWashes >= 3 ? 1 : 0);
            float startDirt = hands != null ? Mathf.Max(hands.Dirt, 0.25f) : 1f;
            bool done = true;
            _scrub.volume = 0.75f;
            _scrub.Play();
            for (int r = 0; r < rounds && done; r++)
            {
                const float len = 3.6f;
                for (float t = 0; t < len; t += Time.deltaTime)
                {
                    if (!AtSink()) { done = false; break; }
                    SinkZone.ShowWater(0.2f);
                    float k = t / len;
                    if (hands != null)
                    {
                        hands.Foam = k < 0.65f ? Mathf.Clamp01(k / 0.35f) : Mathf.Clamp01((1 - k) / 0.35f); // lather, then rinse
                        hands.Wet = 1;
                        // the dirt washes off… but on every round but the last, not all of it
                        float left = r < rounds - 1 ? Mathf.Lerp(0.45f, 0.2f, r / (float)rounds) * startDirt : 0;
                        hands.Dirt = Mathf.Lerp(hands.Dirt, left, Time.deltaTime * 1.3f);
                    }
                    if (Time.frameCount % 20 == 0) MindInput.Buzz(0.12f, 0.04f, true, true);
                    yield return null;
                }
                if (!done) break;
                _ms.AddMinutes(3f);
                _ms.Log.WashMinutes += 3f;
                if (r < rounds - 1)
                {
                    // "not clean yet": a flash of the dirt coming back, a thump of the heart, and it starts again
                    if (hands != null) hands.Dirt = Mathf.Max(hands.Dirt, 0.35f * startDirt + 0.1f);
                    MindAudio.Play2D(MindAudio.Whisper, 0.4f);
                    Voice.Say(_washVoice++ % 2 == 0 ? "wash_notclean" : "wash_again", 1f, true);
                    MindHud.Say(_washVoice % 2 == 1 ? "Not clean enough." : "Not clean enough. Again.", 2.5f);
                    MindAudio.Play2D(MindAudio.Heartbeat, 0.9f);
                    if (MindPost.Instance != null) MindPost.Instance.Beat(1f);
                    _ms.Anxiety += 6f * _sensitivity;
                }
            }
            _scrub.Stop();
            if (hands != null) hands.Foam = 0;

            if (!done)
            {
                // stopped halfway: it's still on them
                if (hands != null) hands.Dirt = Mathf.Max(hands.Dirt, 0.5f * startDirt);
                _ms.Anxiety += 15f * _sensitivity;
                MindAudio.Play2D(MindAudio.Whisper, 0.4f);
                Voice.Say("wash_still", 1f, true);
                MindHud.Say("It's still on me. Not clean enough.", 3f);
                MindInput.Buzz(0.5f, 0.2f, true, true);
            }
            else
            {
                MindAudio.Play2D(MindAudio.Chime, 0.4f);
                _handsDirty = false;
                if (hands != null)
                {
                    hands.Dirt = 0;
                    hands.Raw = Mathf.Min(0.85f, hands.Raw + 0.14f * MindState.Intensity); // washed raw
                }
                _ms.Log.HandWashes++;
                _ms.Anxiety = Mathf.Max(5f, _ms.Anxiety - 40f);
                _calmUntil = Time.time + 6f;
                // relief, but the next trigger comes faster
                _sensitivity = Mathf.Min(2.4f, _sensitivity * 1.2f);
            }
            _washing = false;
        }

        // ---------- voices ----------

        /// <summary>The intrusive thoughts: more often the dirtier the hands and the higher the anxiety.</summary>
        private void IntrusiveThoughts()
        {
            if (_nextIntrusive <= 0) _nextIntrusive = Time.time + 6f;
            bool triggered = _handsDirty || _ms.Anxiety > 35f || Breakable.Shards.Count > 0;
            if (!triggered || _washing || _calming || _resisting || Time.time < _nextIntrusive) return;
            int i;
            do i = Random.Range(0, Intrusive.Length); while (i == _lastIntrusive && Intrusive.Length > 1);
            _lastIntrusive = i;
            if (Voice.Say(Intrusive[i].clip, 0.95f, false))
            {
                MindHud.Say(Intrusive[i].text, 3f);
                if (MindPost.Instance != null) MindPost.Instance.Beat(0.6f);
            }
            float gap = Mathf.Lerp(22f, 8f, Mathf.InverseLerp(30f, 95f, _ms.Anxiety)) / MindState.Intensity;
            _nextIntrusive = Time.time + gap * Random.Range(0.8f, 1.25f);
        }

        /// <summary>Hold B (desktop F): "Okay… breathe." — and again every few seconds while it is held.</summary>
        private void BreatheVoice()
        {
            if (!MindInput.ResistHeld()) { _bHeldFor = 0; return; }
            float before = _bHeldFor;
            _bHeldFor += Time.deltaTime;
            if (_bHeldFor < 0.35f) return; // a quick tap is part of the B-B calm-down, not a hold
            bool first = before < 0.35f;
            if (!first && Time.time < _nextBreatheVoice) return;
            Voice.Say(first ? "breathe" : "breathe2", 1f, true);
            if (first) MindHud.Say("Okay… breathe.", 2.5f);
            _nextBreatheVoice = Time.time + 7f;
        }

        // ---------- panic: what dirty hands feel like ----------

        private void UpdatePanic()
        {
            float a = _ms.Anxiety;
            float target = _handsDirty || Breakable.Shards.Count > 0 ? Mathf.InverseLerp(25f, 90f, a) : Mathf.InverseLerp(55f, 100f, a);
            if (_washing || _calming) target *= 0.5f;
            _panicShown = Mathf.MoveTowards(_panicShown, target, Time.deltaTime * 0.6f);
            float p = _panicShown;
            if (MindPost.Instance != null) MindPost.Instance.Panic = p;
            if (VirtualHands.Instance != null) VirtualHands.Instance.Tremor = Mathf.Clamp01((p - 0.15f) * 1.4f);
            SetLoop(_breath, p > 0.3f ? Mathf.Lerp(0.15f, 0.7f, (p - 0.3f) / 0.7f) : 0);
            SetLoop(_ringing, p > 0.55f ? (p - 0.55f) * 0.9f : 0);
            if (a > 80f && !_inPanic)
            {
                _inPanic = true;
                _ms.Log.PanicAttacks++;
                MindInput.Buzz(0.9f, 0.4f, true, true);
                if (MindPost.Instance != null) MindPost.Instance.Beat(1.5f);
            }
            else if (a < 60f) _inPanic = false;
        }

        private static void SetLoop(AudioSource s, float volume)
        {
            if (s == null) return;
            s.volume = Mathf.MoveTowards(s.volume, volume, Time.deltaTime * 0.8f);
            if (s.volume > 0.01f && !s.isPlaying) s.Play();
            else if (s.volume <= 0.01f && s.isPlaying) s.Stop();
        }

        // ---------- hyper-alert: dirt and danger are noticed everywhere ----------

        private float _nextScanAlert;
        private float _alertRise;

        private float UpdateAlert()
        {
            if (Time.time < _nextScanAlert) return _alertRise;
            _nextScanAlert = Time.time + 0.25f;
            _alertRise = 0;
            var sick = new Color(0.55f, 0.6f, 0.15f);
            foreach (var rb in _grabbables)
            {
                if (rb == null || !rb.gameObject.activeInHierarchy || GrabState.IsHeld(rb)) continue;
                var dish = rb.GetComponent<Dish>();
                var g = rb.GetComponent<Garment>();
                string n = rb.name;
                bool dirty = (dish != null && dish.IsDirty) || (g != null && g.Current == Garment.State.Dirty) || _smudged.Contains(rb)
                             || n.Contains("Crumpled") || n.Contains("Can") || n.Contains("Sock") || n.Contains("Takeaway") || n.Contains("Chips");
                if (!dirty || !MindInput.LookingAt(rb.position, 40f, 2.4f)) continue;
                Glow.On(rb.gameObject, sick, 0.35f); // the eye goes straight to it
                _alertRise += 0.5f;
            }
            foreach (var shard in Breakable.Shards)
                if (shard != null) Glow.On(shard, new Color(1f, 0.25f, 0.2f), 0.35f);
            return _alertRise = Mathf.Min(_alertRise, 3f);
        }

        private void OnStreetSound(string kind, Vector3 pos)
        {
            if (!_active || _ms == null || !_ms.Running) return;
            if (kind != "horn" && kind != "siren" && kind != "dog") return;
            // startle: the heart jumps, and the doubts wake up ("a siren… did I leave the stove on?")
            _ms.Anxiety += 6f * _sensitivity;
            if (MindPost.Instance != null) MindPost.Instance.Beat(1.2f);
            MindInput.Buzz(0.5f, 0.12f, true, true);
            var c = kind == "siren" ? _stove : _door;
            if (c != null) { c.Armed = true; c.CertainUntil = Mathf.Min(c.CertainUntil, Time.time); }
        }

        private Vector3 _brokeAt;

        private void OnBroke(Dish dish, Vector3 at, List<GameObject> shards)
        {
            if (!_active || _ms == null || !_ms.Running) return;
            _brokeAt = at;
            _ms.Anxiety += 25f * _sensitivity;
            if (MindPost.Instance != null) MindPost.Instance.Beat(1.6f);
            MindInput.Buzz(1f, 0.35f, true, true);
            MindAudio.Play2D(MindAudio.Whisper, 0.9f);
        }

        private Check _floor;

        private void OnShardCollected(int left)
        {
            if (!_active || left > 0) return;
            // all of them? …were they? Tiny pieces could be anywhere.
            _ms.Anxiety = Mathf.Max(5f, _ms.Anxiety - 15f);
            if (_floor == null)
                _floor = AddCheck("Floor", new Vector3(_brokeAt.x, 0.15f, _brokeAt.z), null,
                    new[] { "Did I get every piece?", "Someone could cut their foot.", "Check the floor again." }, "Nothing there. …I think.");
            _floor.Armed = true;
            _floor.CertainUntil = Time.time + 12f / MindState.Intensity;
        }

        private void OnExtraWash(Dish d)
        {
            _ms.Log.ExtraDishWashes++;
            _ms.AddMinutes(2f);
            _ms.Anxiety += 5f * _sensitivity;
            MindHud.Say("It still doesn't feel clean. Again.", 2.5f);
        }

        // ---------- checking ----------

        private void OnWasherStarted(WasherMachine w)
        {
            if (_washerDoor != null) _washerDoor.Armed = true;
        }

        private float UpdateChecks()
        {
            float rise = 0;
            var head = MindInput.FlatHead();
            foreach (var c in _checks)
            {
                float dist = Vector3.Distance(head, new Vector3(c.Position.x, 0, c.Position.z));
                if (c == _stove && dist < 2.0f) c.Armed = true;           // you were in the kitchen
                if (c == _door && _ms.Minute > 25f) c.Armed = true;       // a while into the morning

                if (!c.Doubting && c.Armed && Time.time > c.CertainUntil && dist > 2.8f && Time.time > _calmUntil)
                {
                    c.Doubting = true;
                    c.Escalation = 0;
                    c.NextWhisper = Time.time;
                }
                if (!c.Doubting) continue;

                rise += 5f;
                if (c.GlowTarget != null) Glow.On(c.GlowTarget, new Color(1f, 0.55f, 0.35f), 0.4f);
                if (Time.time >= c.NextWhisper)
                {
                    MindAudio.PlayAt(MindAudio.Whisper, c.Position, 1f, 8f);
                    MindHud.Say(c.Doubts[Mathf.Min(c.Escalation, c.Doubts.Length - 1)], 3f);
                    c.Escalation++;
                    c.NextWhisper = Time.time + 12f / MindState.Intensity;
                }
            }
            return rise;
        }

        private void DoCheck(Check c)
        {
            MindAudio.PlayAt(MindAudio.Tick, c.Position, 1f);
            c.Doubting = false;
            c.CertainUntil = Time.time + 15f / MindState.Intensity;   // certainty fades (mild 30 s · moderate 15 s · severe 9 s)
            _ms.Log.Checks++;
            _ms.Log.CheckMinutes += 3f;
            _ms.AddMinutes(3f);
            _ms.Anxiety = Mathf.Max(5f, _ms.Anxiety - 22f);
            if (c.GlowTarget != null) Glow.Off(c.GlowTarget);
            MindHud.Say(c.Relief, 3f);
        }

        // ---------- just right ----------

        private float UpdateCrooked()
        {
            float rise = 0;
            foreach (var c in _crooked)
            {
                if (c.Body == null || c.Fixed) continue;
                bool inView = MindInput.LookingAt(c.Body.position, 35f, 2.6f);
                if (inView)
                {
                    rise += 1.8f;
                    Glow.On(c.Body.gameObject, new Color(1f, 0.9f, 0.3f), 0.3f);
                }

                bool desktopAim = DesktopFallbackPlayer.AimedBody == c.Body;
                if (desktopAim) MindHud.Status("It's crooked. It has to be straight.  G: straighten it");
                bool vrHand = MindInput.HandNear(c.Body.position, 0.2f) && !GrabState.IsHeld(c.Body);
                if (!vrHand) _handTime[c] = 0;
                if ((desktopAim && MindInput.StraightenDown()) || (vrHand && HoldHand(c)))
                    StartCoroutine(Straighten(c));
            }
            return rise;
        }

        private readonly Dictionary<Crooked, float> _handTime = new Dictionary<Crooked, float>();

        private bool HoldHand(Crooked c)
        {
            _handTime.TryGetValue(c, out var t);
            t += Time.deltaTime;
            _handTime[c] = t;
            MindHud.Status($"Straightening…  {Mathf.RoundToInt(Mathf.Clamp01(t / 1.2f) * 100)}%");
            if (t < 1.2f) return false;
            _handTime[c] = -2f;
            return true;
        }

        private IEnumerator Straighten(Crooked c)
        {
            c.Fixed = true;
            var rb = c.Body;
            bool kin = rb.isKinematic;
            rb.isKinematic = true;
            var e = rb.rotation.eulerAngles;
            var from = rb.rotation;
            var to = Quaternion.Euler(0, c.AlignedYaw, 0);
            for (float t = 0; t < 1; t += Time.deltaTime * 2.5f)
            {
                rb.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            rb.transform.rotation = to;
            rb.isKinematic = kin;
            Glow.Off(rb.gameObject);
            _ms.Log.Aligns++;
            _ms.Log.AlignMinutes += 2f;
            _ms.AddMinutes(2f);
            _ms.Anxiety = Mathf.Max(5f, _ms.Anxiety - 12f);
            MindAudio.PlayAt(MindAudio.Tick, rb.position, 0.8f);

            // fixing restarts the loop: sometimes it's "not quite right"
            if (c.Relapses < 2 && Random.value < 0.4f * MindState.Intensity)
            {
                MindHud.Say("There. …No. Not quite right.", 2.5f);
                yield return new WaitForSeconds(2.5f);
                if (rb == null) yield break;
                c.Relapses++;
                rb.transform.rotation = Quaternion.Euler(0, c.AlignedYaw + Random.Range(6f, 10f) * (Random.value < 0.5f ? -1 : 1), 0);
                c.Fixed = false;
            }
            else
            {
                MindHud.Say("Just right.", 2f);
            }
        }

        // ---------- calm down (double B): two slow breaths ----------

        private IEnumerator Calm()
        {
            _calming = true;
            _ms.Log.Calms++;
            float start = _ms.Anxiety;
            float target = Mathf.Max(5f, start * 0.35f);
            const float breath = 8f; // 4 s in, 4 s out
            for (int b = 0; b < 2; b++)
            {
                MindAudio.Play2D(MindAudio.Breath, 0.5f);
                for (float t = 0; t < breath; t += Time.deltaTime)
                {
                    float total = (b * breath + t) / (2 * breath);
                    _ms.Anxiety = Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, total));
                    // a soft pulse that follows the breathing rhythm
                    if (Time.frameCount % 30 == 0) MindInput.Buzz(0.08f + 0.12f * Mathf.Sin(t / breath * Mathf.PI), 0.05f, true, true);
                    yield return null;
                }
            }
            MindAudio.Play2D(MindAudio.Chime, 0.35f);
            _calmUntil = Time.time + 10f;
            _calmReadyAt = Time.time + 20f;
            _calming = false;
        }

        // ---------- heartbeat: speed = anxiety ----------

        private void Heartbeat()
        {
            if (Time.time < _nextBeat) return;
            float a = _ms.Anxiety / 100f;
            _nextBeat = Time.time + Mathf.Lerp(1.05f, 0.36f, a);
            if (a < 0.18f) return;
            MindAudio.Play2D(MindAudio.Heartbeat, Mathf.Lerp(0.15f, 0.95f, a));
            if (MindPost.Instance != null) MindPost.Instance.Beat(a);
            MindInput.Buzz(Mathf.Lerp(0.15f, 0.7f, a), 0.07f, true, true);
        }
    }
}
