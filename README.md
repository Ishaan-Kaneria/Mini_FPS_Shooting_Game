<div align="center">
  <img src="Docs/images/kesar/rooftops.svg" width="100%" alt="KESAR — One City. Endless Choices. The pixel skyline of Old Kesar at dusk.">
  <br><br>
  <img src="Docs/images/kesar/stack.svg" width="600" alt="Unity 6 · C# · URP · In development">
  <br><br>
  <strong><a href="#gameplay">Gameplay</a> • <a href="#gallery">Gallery</a> • <a href="#features">Features</a> • <a href="#roadmap">Roadmap</a></strong>
</div>

## Explore Kesar

**Kesar** is an open-world life and action game set in the Vara Basin. Your first morning starts at home in Desai ni Pol. Patel-bhai needs someone to deliver groceries across the neighbourhood. Walk to Manek Bazaar, take the car out, or stop for a cutting chai on the way.

<table>
  <tr>
    <td width="50%" align="center"><img src="Docs/images/kesar/panorama.jpg" alt="Colourful shop houses lining the main road through Old Kesar"><br><b>City panorama</b></td>
    <td width="50%" align="center"><img src="Docs/images/kesar/horizon.jpg" alt="The pale blue Horizon saloon at a crossing in Kesar"><br><b>Vehicle showcase</b></td>
  </tr>
  <tr>
    <td align="center"><img src="Docs/images/kesar/character.jpg" alt="Third-person view down a residential lane by the family home"><br><b>Character view</b></td>
    <td align="center"><img src="Docs/images/kesar/bazaar.jpg" alt="Shoppers walking between the painted storefronts of Manek Bazaar"><br><b>Indian bazaar</b></td>
  </tr>
</table>

## Gameplay

The first working day takes you from **Patel Kirana** to **Mehta Sweets** and the **pharmacy**. Finish all three deliveries to earn 150 credits, then head home to tell Ba how it went.

<table>
  <tr>
    <td width="50%" align="center"><img src="Docs/images/kesar/driving.gif" alt="The starter car from the kerb, the Drive prompt and the driver's view"><br><b>Driving</b> · From the kerb to the wheel</td>
    <td width="50%" align="center"><img src="Docs/images/kesar/combat.gif" alt="First-person melee combination in an animation test"><br><b>Combat</b> · First-person punch combo</td>
  </tr>
  <tr>
    <td align="center"><img src="Docs/images/kesar/clothing.gif" alt="Four residents modelling patterned tops and trousers"><br><b>Clothing</b> · Outfits around town</td>
    <td align="center"><img src="Docs/images/kesar/interaction.gif" alt="Selecting a folded indigo kurta, unfolding it and trying it on"><br><b>Interaction</b> · Try on a kurta</td>
  </tr>
</table>

<sub>The previews use development builds. Combat shows an animation test, and the other three GIFs cycle through screenshots.</sub>

## The World

Old Kesar sits on the west bank of the Vara. The first playable neighbourhood covers **768 × 768 metres**. Its **825 buildings** use **22 designs**, from courtyard homes to shops with flats upstairs.

[![Kesar city plan with the playable neighbourhood enlarged. The family home is north-west of Patel Kirana, just off Manek Bazaar.](Docs/images/kesar/city.svg)](Docs/images/kesar/city.svg)

[City plan](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/WorldPlan/layers/kesar.json) · [Neighbourhood streets](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/WorldPlan/layers/neighbourhood.json) · [Generate the interactive map](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/WorldPlan/README.md)

## Features

| Feature | Status | What to expect |
| --- | --- | --- |
| [Streets and interiors](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Docs/KESAR_SCENE.md) | Integrated | Shop shutters, stairways and furnished rooms. |
| [Delivery jobs](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Docs/JOBS_REPORT.md) | Approved | Three routes worth 150 credits in total. |
| [Starter car](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Runtime/KesarVehicle.cs) | Approved | Two camera views and visible crash damage. |
| [Save and continue](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Runtime/KesarSave.cs) | Integrated | Position, doors, credits, jobs and car condition. |
| [Wardrobe](Docs/images/kesar/interaction.gif) | Tested | Try on clothes and pay at the counter. |
| [Melee](Docs/images/kesar/combat.gif) | In development | Punches, kicks and hit reactions under review. |
| [Police and traffic](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Docs/MASTER_ROADMAP.md) | Planned | Wanted levels, pursuit, civilian drivers and theft. |

## Engineering

[![WorldPlan supplies stable plot IDs to FPSKit. Unity streams the generated tiles during play and KesarSave writes changes through Save v2.](Docs/images/kesar/architecture.svg)](Docs/images/kesar/architecture.svg)

A shop can share its design with dozens of others and still have its own front door. The save records the **placement ID** and **door name**, so opening one shop leaves the others alone.

[Scene generator](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Editor/FPSKitKesar.cs) · [Tile streaming](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Runtime/WorldStreamer.cs) · [Interaction logic](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Runtime/KesarInteract.cs) · [Save system](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Runtime/KesarSave.cs)

## Roadmap

[![PT-1a starter car approved. PT-1b A body and combat in development. B police, C traffic and theft, then D shops and storage are planned.](Docs/images/kesar/roadmap.svg)](Docs/images/kesar/roadmap.svg)

The next build focuses on how people move, fight and react to impacts. The [master roadmap](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Docs/MASTER_ROADMAP.md) tracks acceptance criteria, known issues and the milestones leading to a public demo.

## Gallery

| ![The blue walls and gate of the family home](Docs/images/kesar/home.jpg) | ![A shop interior with stocked wooden shelves](Docs/images/kesar/kirana.jpg) |
| :---: | :---: |
| **The family home** | **Behind the counter** |
| ![Pedestrians at a zebra crossing between brightly painted buildings](Docs/images/kesar/crossing.jpg) | ![A road along the water with a distant tower on the horizon](Docs/images/kesar/river.jpg) |
| **Street crossing** | **Along the Vara** |

## Documentation

[Setup](#setup) · [Controls](#controls) · [Credits](#credits) · [Contributing](CONTRIBUTING.md)

### Setup

The [Kesar development branch](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/tree/9d5b43d8a54282f21673c0cb68bebe43c142cb6d) contains the Unity project for this preview. Some captures show newer work, including the clothing shop and melee tests. The default branch still builds the [original arena game](Docs/ARENA_GAME.md).

1. Install **Unity 6000.6.0f1** and **Git LFS**. The project pins **URP 17.6.0** in its [package manifest](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Packages/manifest.json).
2. Clone the repository and download the large assets.

   ```bash
   git clone --branch claude/gifted-lamport-ho6dv7 --single-branch \
     https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game.git
   cd Mini_FPS_Shooting_Game
   git lfs pull
   ```

3. Open the project in Unity. Some [licensed packs](Docs/ARENA_GAME.md#building-it-yourself) require a separate import from your Unity account.
4. The generated Kesar scenes are excluded from Git. If you have no local scene, choose **FPSKit → Kesar → Rebuild Kesar (long)**. See the [scene guide](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Docs/KESAR_SCENE.md) for generation details.
5. Choose **FPSKit → Kesar → Open Kesar (all nine tiles)** and press **Play**.

Looking for the original **Mini FPS Shooting Game**? [Play the arena version in a browser](https://minifpsshootinggame.netlify.app) or read its [setup and controls](Docs/ARENA_GAME.md).

### Controls

| Action | Default input |
| --- | --- |
| Walk / look | WASD / mouse or arrow keys |
| Sprint / crouch | Shift / Left Ctrl |
| Use a door, collect a parcel, deliver it or get in and out of a car | E |
| Grab / throw / put back (object tests) | G / F / R |
| Switch camera | C |
| Drive / handbrake / horn | WASD / Space / H |
| Dashboard / pause | Tab / Esc |

### Credits

Created by [Ishaan Kaneria](https://github.com/Ishaan-Kaneria). The banner adapts the [game menu](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Scripts/Runtime/KesarMenuScreens.cs) with [Silkscreen](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Resources/KesarUI/Fonts/Silkscreen_OFL.txt) and [Pixelify Sans](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/Assets/Resources/KesarUI/Fonts/PixelifySans_OFL.txt). The map uses the project's [WorldPlan export](https://github.com/Ishaan-Kaneria/Mini_FPS_Shooting_Game/blob/9d5b43d8a54282f21673c0cb68bebe43c142cb6d/WorldPlan/export/m4_map.json).

[MIT licence](LICENSE) · [Asset credits](LICENSES.md) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Motion capture licences](Docs/MOCAP_LICENSES.md)

---

<div align="center">
  <strong>K E S A R</strong><br>
  <em>One City. Endless Choices.</em>
</div>
