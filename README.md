# Saturday Studio – S2 (Salih Gulbay)

A small exploratory VR apartment made with **Meta Building Blocks** for **Unity 6000.6** (URP).

## Open
1. Clone this repository and add the folder in Unity Hub (Unity 6000.6.x).
2. Open `Assets/SaturdayStudio/Scenes/SaturdayStudio.unity` and press Play.

## In VR (Quest / Meta XR Simulator)
- **Move:** left thumbstick · **Turn:** right thumbstick
- **Grab:** grip button or hand pinch (Grab Interaction Building Block)
- **Make the bed:** point the ray at the bed and press the trigger / pinch

<<<<<<< Updated upstream
## Without a headset (desktop test mode, starts automatically)
WASD walk · mouse look · E or click: pick up / drop / use · Q or right-click: throw · scroll: hold distance
=======
## Without a headset (desktop test mode, starts automatically in the Editor)
WASD walk · Shift run · mouse look · E or click: pick up / drop / use · Q or right-click: throw · scroll: hold distance · Esc: free the cursor

## Two minds: VS1 ADHD · VS2 OCD
A **start menu** stands in front of you: choose **VS1 · ADHD** or **VS2 · OCD**, a level (**mild / moderate / severe**), then **Start**
(VR: point the ray and press the trigger, or touch a button · desktop: aim + E). Same room, same four chores, only the mind changes.
A **clock standing on top of the TV** shows the time (10:00 → 13:00, about **4 real minutes**); the **TV** shows the to-do list with progress bars
and the controls for the chosen mind. The TV is the only written text in the apartment (no wall note, washer display, watch or desktop hints).
At 13:00 (or when everything is done) the doorbell rings and a **result page** appears on the TV and then, larger, in the intro room:
a bar per chore, a stacked bar of where the three hours went (phone / zoning out, or washing / checking / straightening, vs. chores), and the key counts,
and the menu returns to play again.
To switch mind or level mid-morning, use the green **EXIT** sign on the front door (VR: point + trigger, or hold a hand on it ·
desktop: aim + E): it fades out and brings you back to the start menu.

| | VS1 · ADHD – attention drifts away | VS2 · OCD – attention gets stuck |
|---|---|---|
| What happens | Slow start on boring dishes · zone-outs (blur + grey, clock ×4, can't grab) · other chores glow and call · phone buzzes and steals 15–30 min · washer beep is easy to miss; laundry left 50 min must be rewashed | Dirty things make the hands feel contaminated, and it spreads · washing hands calms only briefly · doubt about stove / door / washer (certainty fades after 20 s) · crooked things pull at you · dishes "still don't feel clean" |
| VR controls | **A** ×3: snap back | Hands under the **tap**: wash (the dirt fades off your hands) · hand on **stove knobs / door / washer door**: check · hand next to a crooked object: straighten · hold **B**: resist · **B twice**: calm down (two slow breaths) |
| Desktop keys | **R** ×3: snap back | **E** at tap / stove / door / washer · **G**: straighten · hold **F**: resist · **F twice**: calm down |

Code: `Assets/SaturdayStudio/Scripts/Minds/`.

**Feel the difference.** VS1 · ADHD: when the phone rings the whole flat blurs and greys and only the phone stays sharp;
look at it and 20–30 minutes vanish into the feed; street noises pull you out of the window. VS2 · OCD: dirty hands
show real grime that spreads from the fingertips; panic builds (heartbeat, fast breathing, ringing ears, a red,
grainy, pulsing tunnel, shaking hands); washing is a ritual: soap, scrub, rinse, and again (1–3 rounds), and stopping
halfway brings the dirt back; skin turns red after many washes; whispered intrusive thoughts in both ears ("Someone will die if I don't clean.",
"Everything is dirty.", more often as anxiety rises), "Not clean enough." between washing rounds, and holding **B** says "Okay… breathe."
(voice lines in `Resources/Voices`, made with the macOS Samantha voice and whispered); dirt and trash catch your eye; a horn or siren wakes the doubts.
Plates, bowls and mugs **shatter** when dropped: pick up every piece (hand on it / E), and OCD keeps asking whether you got them all.

**Hands:** the textured hand model (`VR_3d_ASSETS/HANDs`, right hand, mirrored for the left), baked by
*Saturday Studio → Hands → Build Hand Assets* into `Resources/Hands` (it follows Meta's tracked wrist; fingers don't bend).
**Sound:** all synthesised in code: street ambience through the balcony, cars, horns, a siren, birds, voices, a dog,
footsteps, water, the washer, and pick-up / impact sounds per material (`Soundscape.cs`, `Sfx.cs`).
>>>>>>> Stashed changes

## Chores
- Carry the dirty dishes to the sink to wash them
- Make the bed
<<<<<<< Updated upstream
- Put the dirty clothes from the laundry basket into the washing machine
- Hang the wet clothes on the drying rack
=======
- Put the dirty clothes from the laundry basket into the washing machine; after the wash they come out on top of the machine, wet
- Hang the wet clothes on the drying rack by the window; they dry after a few seconds
- Put the clean dishes in the drying rack next to the sink
- Clean the floor: take the floor brush standing by the kitchen by the top of its stick (no kneeling) and push its head over each stain; it shrinks as you scrub, faster if you rub back and forth. Let go and the brush stands back up (ADHD only; the OCD morning has no stains)
>>>>>>> Stashed changes

The note on the wall tracks progress. All grabbable objects are custom procedural meshes (`Assets/SaturdayStudio/Meshes`), built by `Saturday Studio → Build Room`.
