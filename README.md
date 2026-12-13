
# VAR Project - Barman Skills

## Synopsis

Barman Skills is an immersive educational Virtual Reality application designed for academic environments to teach professional bartending. The platform bridges the gap between theoretical knowledge and practical execution by simulating a realistic bar environment.

## Documentation

https://app.notion.com/p/VAR-PROJECT-DOCUMENTATION-3f724d958f7780f7adc7d39092731e71

## External assets

All third-party assets used in the Unity project (repository root), with their authors and licenses.

### 3D models (Sketchfab, CC BY 4.0)

Licensed under [Creative Commons Attribution 4.0](http://creativecommons.org/licenses/by/4.0/). Imported as `.glb` in `Assets/Prefabs/`.

| Model | Author | Source | File |
|---|---|---|---|
| 765027 Loft Lightstar pendant lamp | [LIGHTSTAR GROUP](https://sketchfab.com/LIGHT_STAR_GROUP) | [Sketchfab](https://sketchfab.com/3d-models/765027-loft-lightstar-pendant-lamp-a6cfbc66f2c445b19ee42e9cfe643cd5) | `765027_loft_lightstar_pendant_lamp.glb` |
| Armchair | [saintkastiell](https://sketchfab.com/saintkastiell) | [Sketchfab](https://sketchfab.com/3d-models/armchair-a06728bf03d04de5a10a8a7c5ebc62d6) | `armchair.glb` |
| Bar & Cafe Furniture - Bar chair | [Andy.Honor](https://sketchfab.com/Andy.Honor) | [Sketchfab](https://sketchfab.com/3d-models/bar-cafe-furniture-bar-chair-74715073e76c4206afeab1ce070921a2) | `bar__cafe_furniture_-_bar_chair.glb` |
| "BAR" sign board | [alina_dreiman](https://sketchfab.com/alina_dreiman) | [Sketchfab](https://sketchfab.com/3d-models/bar-sign-board-9c350441b24a44deb924487a92b52b33) | `bar_sign_board.glb` |
| Bar Table | [CommonSpence](https://sketchfab.com/commonspence) | [Sketchfab](https://sketchfab.com/3d-models/bar-table-4517652104744f4981defb6d4d18e481) | `bar_table.glb` |
| Generic Modern Chair | [¡Jacques](https://sketchfab.com/iJacques) | [Sketchfab](https://sketchfab.com/3d-models/generic-modern-chair-a3de0188b33d4994ab278c1a7e1a38e9) | `generic_modern_chair.glb` |
| Industrial Diamond Pendant Light | [Blizzy](https://sketchfab.com/jeffbas) | [Sketchfab](https://sketchfab.com/3d-models/industrial-diamond-pendant-light-f011347c01e647f4acfa1bf42e44716d) | `industrial_diamond_pendant_light.glb` |
| wall lamp | [Black Snow](https://sketchfab.com/BlackSnow02) | [Sketchfab](https://sketchfab.com/3d-models/wall-lamp-e1d7c30cf46f4ac69f4b868f0b1b5561) | `wall_lamp.glb` |
| Bar Glasses | [Saandy](https://sketchfab.com/Saandy) | [Sketchfab](https://sketchfab.com/3d-models/bar-glasses-c466971661f04251b159319b7dcc50a5) | `bar_glasses.glb` |
| Ice Cube | [Adamante](https://sketchfab.com/Adamante) | [Sketchfab](https://sketchfab.com/3d-models/ice-cube-9843aff0343c45ad9aa2ba671b8feda6) | `Ingredients/ice_cube.glb` |
| Limes should be free | [LordCinn](https://sketchfab.com/LordCinn) | [Sketchfab](https://sketchfab.com/3d-models/limes-should-be-free-ff79de6334604137adef2d0ddde70991) | `Ingredients/limes_should_be_free.glb` |

Other models: Grain scoop by [shuvalov.di](https://sketchfab.com/shuvalov.di) ([Sketchfab](https://sketchfab.com/3d-models/grain-scoop-9316aaafac1d40679b309f953fabb53f), Sketchfab Standard license), `grain_scoop.glb`; Greek Olives by [rockefinger](https://sketchfab.com/rockefinger) ([Sketchfab](https://sketchfab.com/3d-models/greek-olives-cce6a8ee6d40481588bf5c5effe2578b), CC BY-NC 4.0), `Ingredients/greek_olives.glb`.

Bottles: [Bottles - Bar](https://www.cgtrader.com/free-3d-models/food/beverage/bottles-bar) by [cferrariarq](https://www.cgtrader.com/designers/cferrariarq) (CGTrader, Royalty Free License), `3D models/BOTTLES 2.fbx` and `3D models/BOTTLES 2 (1).fbx`.

[20 Liquor bottles](https://sketchfab.com/3d-models/20-liquor-bottles-4729b1cfa5b74db68924190242f8ac76) by [Yannick Deharo](https://sketchfab.com/YannickDeharo) (Sketchfab, CC BY-SA 4.0), `3D models/Bottles3D.fbx`.

## Assignment 3: Interaction

Scene: `Assets/Scenes/A3-Interaction.unity`.

Scripts:
- `InteractionSensor`: raycast from the centre of the camera; highlights the `Interactable` you look at and calls `Interact()` on click.
- `Interactable`: shared base class of every interactable object; adds the glow and the prompt on the object you look at.
- `BottlePour`: pick up the bottle, tilt it to pour a coloured stream into a glass, put it back on the shelf.
- `DrinkGlass`: the glass fills with the poured colour; it can be picked up, put down and drunk.
- `IceScoop`: pick up the ice scoop, fill it from the ice behind the sink (`IceBucket`, never runs out) and drop the cubes into a glass (`IceCube`: rigidbodies that fall and float in the drink).
- `LimeSource`: take a lime wedge from the tray next to the ice (never runs out) and put it on the rim of a glass.
- `DragFurniture`: chairs, stools and tables (rigidbodies) can be dragged and rotated.
- `PlayerPush`: the player pushes furniture by walking into it.
- `LiquidVisuals`: helper for the liquid and see-through glass materials.

Controls:
- WASD / mouse: move / look
- Left click or E: pick up, put down, interact
- Right click or Q: pour (bottle) / drink (glass) / take or drop ice (scoop) / put the lime on the rim (lime)
- Hold left click: drag furniture; mouse wheel or Q / R: rotate it

Design decisions (desktop version):
- Sensor: a raycast from the centre of the camera (`InteractionSensor`, max distance 25 scene units), so you interact with what you look at; a small neutral dot marks the centre of the screen.
- Signifier: only the interactable you are aiming at glows (emission, intensity 0.2) and shows a prompt with the key and the action, e.g. "[Left click / E] Take a lime wedge". Nothing else is highlighted.
- Contract: the abstract class `Interactable` (`Prompt`, `CanInteract`, `Interact()`, glow). The sensor only knows this class: no tags, no type checks, no `SendMessage`. Adding an object means writing a new subclass.
- Feedback: every object reacts in its own way: the bottle tilts and pours a stream that fills the glass, the glass rises to drink and empties, the scoop dips into the ice and the cubes fall and float in the drink, the lime wedge sits on the rim and follows the glass, furniture slides and collides. While an object is in hand, a hint at the bottom of the screen shows its commands. Input uses the new Input System.
