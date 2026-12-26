# DragonLord 🐉

**Say "Dracarys." Mean it.**
A voice-controlled dragon game where the sheep dodge and the guards think.

▶ **Play it on itch.io:** https://encore-72.itch.io/dragonlord  

## About

You command your dragon by speaking **High Valyrian** into your microphone. Mount it, take to the skies, hunt sheep to restore your fire, and burn the fort gate while the town's guards fight back.

DragonLord started as my MSc project for *Game Development with Generative AI* at Kingston University. The main focus is **game AI**: every sheep and guard makes its own decisions. I tested the AI variants against each other in controlled experiments.

|Say|Action|
|-|-|
|**Dohaeris**|Mount the dragon|
|**Soves**|Take off|
|**Dracarys**|Breathe fire|
|**Lykiri**|Land|

## AI systems

### Sheep: finite-state machine with flocking and threat prediction

* The states are **Graze → Alert → Flee → Dodge**.
* **Flocking** (separation, alignment, cohesion) keeps the herd together while it flees.
* **Fire dodging**: a sheep predicts where the dragon's flame will land and steps sideways out of the cone instead of running straight ahead.

### Guards: Bayesian belief filter

* Each guard keeps a probability that an attack is coming and updates it from evidence: the dragon's distance and altitude, fire seen nearby, and alarms raised by other guards.
* Only a belief above a threshold triggers the alarm. A dragon flying high may pass unnoticed, while a low dive is noticed quickly.
* **Spearmen** throw, run out of spears and return to the armoury. **Crossbowmen** on the walls reload between shots. Guards take cover behind crates when fire comes their way.
* Guards move with **NavMesh pathfinding**.

### Voice control

* Offline keyword recognition through the Windows speech API (`KeywordRecognizer`). No internet connection is needed.

### Debug view

* Press **F3** in game to see every guard's belief and every sheep's state, live above their heads.

## Evaluation

I ran an automated experiment runner (in `Evaluation/`) to compare the AI variants. Each paired run used the same seed.

* **Sheep:** full FSM + dodge vs. flee-and-flock only. Measured survival and time-to-catch.
* **Guards:** Bayesian belief vs. a distance-threshold baseline. Measured detection time and false alarms.
* The statistics were Wilcoxon signed-rank and Fisher exact tests, with Wilson confidence intervals.

## Features

* Main menu with **Easy / Normal / Hard** difficulty. The difficulty scales dragon health, guard accuracy and reaction time, gate health and sheep intelligence.
* **15 achievements** with House of the Dragon-inspired names, from your first "Dohaeris" to conquering the fort on Hard.
* Pause menu and settings for master volume, music and mouse sensitivity, saved between sessions.
* Root-motion dragon with banked flight, a gliding flared landing and a camera-shake touchdown.

## Tech

* **Unity 6** (6000.6.3f1), Universal Render Pipeline
* C#: CharacterController, Animator root motion, NavMesh, uGUI + TextMesh Pro
* Windows speech recognition

## Running the project

1. Install Git LFS, then clone the repo.
2. Open the folder in **Unity Hub** with Unity **6000.6.3f1**.
3. Open `Assets/Scenes/MainMenu.unity` and press Play.

\*\*Note:\*\* Third-party art and all audio are not included for licensing reasons. Download the packs listed in \*\*Credits\*\*, or play the full game on itch.io.

## Project structure

```
Assets/
  Scripts/      Dragon, AI (SheepAI, GuardAI), player, fort
  UI/           Menus, achievements, settings, difficulty, audio manager
  Editor/       Asset usage report tool
  Scenes/       MainMenu, SampleScene (game)
Evaluation/     Experiment runner used for the AI comparison (outside Assets)
```

## Credits

**Design, AI behaviour design, level design, experiments and testing:** Mann Mistry
**Code:** written with the help of Claude (Anthropic)

**3D art and environments (Unity Asset Store)**

* Fantasy landscape: https://assetstore.unity.com/packages/slug/103573
* Slavic Medieval Village Free (EmaceArt): https://assetstore.unity.com/packages/3d/environments/fantasy/free-fantasy-medieval-houses-and-props-pack-167010
* Medieval Castle - Modular (Advance Studios): https://assetstore.unity.com/packages/3d/environments/fantasy/medieval-castle-modular-282498
* Low Poly Fantasy Village Environment (OccaSoftware): https://assetstore.unity.com/packages/slug/286054
* Free Low Poly Nature Forest (Pure Poly): https://assetstore.unity.com/packages/3d/environments/landscapes/free-low-poly-nature-forest-205742
* Terrain Sample Asset Pack (Unity Technologies): https://assetstore.unity.com/packages/3d/environments/landscapes/terrain-sample-asset-pack-145808
* Dragon PBR: https://assetstore.unity.com/packages/3d/characters/creatures/dragon-pbr-94333

**Characters and props**

* Animated Goat and Sheep (UrsaAnimation): https://assetstore.unity.com/packages/3d/characters/animals/animated-goat-and-sheep-3d-low-poly-free-251910
* Free Low Poly Human - RPG Character (Blink): https://assetstore.unity.com/packages/3d/characters/humanoids/fantasy/free-low-poly-human-rpg-character-219979
* Modular Fantasy Knight Character: https://assetstore.unity.com/packages/3d/characters/humanoids/fantasy/modular-fantasy-knight-character-276754
* 3D Medieval Weaponry (AdobeMano): https://assetstore.unity.com/packages/3d/props/3d-medieval-weaponry-308065
* Stylized Crossbow (miaumori): https://assetstore.unity.com/packages/3d/props/weapons/stylized-crossbow-243342

**Music and sound (used in the released game, not included in this repo)**

* Free Fantasy Medieval Ambient Music Pack (alkakrab): https://alkakrab.itch.io/free-fantasy-medieval-ambient-music-pack
* Deadly Creatures Pack 1 (ShashiRaj Productions): https://assetstore.unity.com/packages/audio/sound-fx/creatures/deadly-creatures-pack1-v1-280813
* Nature - Essentials: https://assetstore.unity.com/packages/audio/ambient/nature/nature-essentials-208227
* Sound effects from freesound.org by milkotz, garyq, shannonahoniball, bevibeldesign, ogsoundfx, qubodup, adharca, soundmast123 and 2create

Licence

Code: MIT. See LICENSE. Third-party assets remain under their original licences.

## 

