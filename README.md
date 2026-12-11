
# VAR Project - Barman Skills

## Synopsis

Barman Skills is an immersive educational Virtual Reality application designed for academic environments to teach professional bartending. The platform bridges the gap between theoretical knowledge and practical execution by simulating a realistic bar environment.

## Documentation

https://app.notion.com/p/VAR-PROJECT-DOCUMENTATION-3f724d958f7780f7adc7d39092731e71

## External assets

All third-party assets used in the Unity project (`BartendingVR/`), with their authors and licenses.

### 3D models (Sketchfab, CC BY 4.0)

Licensed under [Creative Commons Attribution 4.0](http://creativecommons.org/licenses/by/4.0/). Imported as `.glb` in `BartendingVR/Assets/Prefabs/`.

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
## Assignment 3: Interaction

Scene: `Assets/Scenes/A3-Interaction.unity`.

Scripts:
- `InteractionSensor`: raycast from the centre of the camera; highlights the `Interactable` you look at and calls `Interact()` on click.
- `Interactable`: shared base class of every interactable object; adds the glow and the prompt on the object you look at.
- `BottlePour`: pick up the bottle, tilt it to pour a coloured stream into a glass, put it back on the shelf.
- `DrinkGlass`: the glass fills with the poured colour; it can be picked up, put down and drunk.
- `DragFurniture`: chairs, stools and tables (rigidbodies) can be dragged and rotated.
- `PlayerPush`: the player pushes furniture by walking into it.
- `LiquidVisuals`: helper for the liquid and see-through glass materials.

Controls:
- WASD / mouse: move / look
- Left click or E: pick up, put down, interact
- Right click or Q: pour (bottle) / drink (glass)
- Hold left click: drag furniture; mouse wheel or Q / R: rotate it
