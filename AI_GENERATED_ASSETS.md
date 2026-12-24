# AI-generated assets

This file lists the assets in this project that were made with AI: the 3D models generated with Meshy AI, the
assets made from them, and the meshes, textures and materials made by the project's builder tools in the Unity
Editor. Most of them have the Unity label AIGenerated. To list those, type l:AIGenerated in the Project window
search bar.

Labels checked: 22 December 2026. Scene: Assets/Scenes/SampleScene.unity.

## Meshes generated with Meshy AI

Each model has its texture and .mtl file next to it, all labelled AIGenerated.

- Dark mountain rocks → Big rocks/Meshy_AI_dark_mountain_rocks_2_1018155519_texture.obj → used in SampleScene: yes, the 16 BigRock objects under Rocks
- Alien rock model (crystals) → lowres crystal/Meshy_AI_alien_rock_model_1018171215_image-to-3d-texture.obj → used in SampleScene: yes, the 9 objects under Crystals
- Alien rocks, low poly → small rocks/small rock.obj (renamed; its texture and .mtl still have the Meshy name) → used in SampleScene: yes, the 6 small rock objects
- Spaceship ("Spaceship_with_lab_ha…") → SpaceShip_other/Meshy_AI_Spaceship_with_lab_ha_1016224402_image-to-3d-texture.obj → used in SampleScene: yes, SpaceShip_2
- Dark ground slab → ground/Meshy_AI_Dark_ground_slab_1016165441_image-to-3d-texture_obj 1/…obj → used in SampleScene: only inside MassiveAliendGround (its 4 copies in the scene are switched off)
- Alien rock formation → Crystal/Meshy_AI_alien_rock_formation_1018151409_image-to-3d-texture.obj → used in SampleScene: no
- Low-res metal box → MetalBox/Meshy_AI_low_res_metal_box_3d_1019015116_image-to-3d-texture.obj → used in SampleScene: no
- Spaceship base and roof (split into parts) → spaceship two parts/Meshy_AI_Spaceship_Base_and_Roof_20261016_part-segmentation_split.obj → used in SampleScene: no
- Symmetrical landed spaceship → spaceship/Meshy_AI_Symmetrical_Landed_Sp_1014194202_image-to-3d-texture (1).glb → used in SampleScene: no (Unity can't import .glb without a glTF package)
- Volumetric crystal tree (remeshed) → Meshy_AI_RemeshedVolumetricCrystalTree_20261224_texture_remesh_tri_obj/Meshy_AI_RemeshedVolumetricCrystalTree_20261224_texture_remesh_tri.obj → used in MainScene: yes, the 17 crystal trees

## Meshy downloads still zipped (not imported)

- other textures/Meshy_AI_dark_mountain_rocks_2_1018155519_texture_obj.zip
- other textures/Meshy_AI_low_res_metal_box_3d_1019015116_image-to-3d-texture_obj.zip
- other textures/Meshy_AI_three_metal_blocks_1019012700_image-to-3d-texture_obj.zip
- spaceship/Meshy_AI_Spaceship_with_deeper_1016230618_image-to-3d-texture_obj.zip
- Flashlight/Meshy_AI_Alien_Craggy_Rocks_1019004304_image-to-3d-texture_obj.zip (a rock model, despite the folder)

## Made from the Meshy models

lowres mountains/Mountain_LowTex (prefab, material and Mountain_LowTex_512.png) → the Meshy mountain mesh with
  its texture shrunk from 4096 to 512 pixels. Labelled AIGenerated.
 ground/MassiveAliendGround.prefab → built from the Meshy ground slab. Labelled AIGenerated.
Performance/Optimised Meshes/SpaceShip_2 (optimised).asset and Crystal (optimised).asset → lighter copies of
  the Meshy spaceship (1,535,528 → 216,194 triangles) and crystal (395,742 → 28,274 triangles) meshes, made with
  Unity's mesh LOD generator. Used by SpaceShip_2 and the 9 crystals. Labelled AIGenerated.
SpaceshipInterior/Generated/SpaceShip_2 (door cut).asset → the optimised ship mesh with the triangles in the
  doorway removed, so the sliding door can be seen and walked through. Used by SpaceShip_2/default. Labelled
  AIGenerated.
Environment/RockBase/Materials/BigRock_SandBase.mat, Mountain_LowTex_SandBase.mat, Crystal_SandBase.mat and
  CrystalTree_SandBase.mat → copies of the Meshy rock, crystal and crystal tree materials with grey sand blended over
  the bottom, so the rocks run into the ground without a hard line. On the crystal trees the sand goes up to the
  middle of the trunk. They use the shader Environment/RockBase/Shaders/RockSandBase.shader and the sand
  texture Environment/RockBase/Textures/GreySand.png, both made with Tools > Environment > Add Sand To Rock Bases.
  Used by the BigRock and Mountain_LowTex rocks, the 9 crystals and the 17 crystal trees. Labelled AIGenerated.
 ground/alienground.prefab and ground/BigAlienGround .prefab → first built from the Meshy ground slab, but the
  prefab they pointed to has been deleted, so they now show "Missing Prefab" and contain no mesh. Not labelled.

## Sounds

 PlayerFlashlight/Audio/FlashlightClick.wav → a trimmed copy of the click sound supplied by the developer
  (clicking_sound_flash_#2-1797865113500.mp3, in the project folder outside Assets/). Where the original came from: eleven labs
- Environment/Footprints/Audio/SoilWalk_01.wav to SoilWalk_06.wav and SoilRun_01.wav to SoilRun_07.wav → single
  footsteps cut from the walking sound supplied by the developer (walking_on_soil_sand_#3-1798022317091.mp3, in the
  project folder outside Assets/). Each one starts where its step starts and ends with a short fade-out. The walking
  steps come from the first 4 seconds of the recording and the running steps from the middle. They play when the
  player walks or runs on the ground. Labelled AIGenerated. Where the original came from: eleven labs
- Environment/ShipSounds/Audio/MetalWeldingMachine.mp3 → an unchanged copy of the machine and metal welding sound
  supplied by the developer (MACHInd-Metal_welding_machin-Elevenlabs.mp3, in the project folder outside Assets/). It
  plays once, quietly, the first time the player walks out of the ship. Labelled AIGenerated. Where the original came
  from: eleven labs
- Survival/Audio/NightVisionOn.wav → an unchanged copy of the night vision sound supplied by the developer
  (sound-effect-night-vision-2_130bpm_C#.wav, in the project folder outside Assets/). It plays when the player
  switches night vision on. Labelled AIGenerated. Where the original came from: eleven labs

## Not AI-generated

ground/AlienGround/ → the ground you see in the scene (AlienGroundSurface and the three ground blocks in
  Blocks/). The mesh is plain boxes laid over the Meshy slab layout. The AlienGround_Albedo and AlienGround_Normal
  textures  (a Voronoi cell pattern)
- Monster, puzzles, inventory gear and grenades → built from Unity primitives and meshes made by code at runtime or
  by the scripts in each folder's Editor/ folder. They are not saved as asset files.
- Flashlight/Misc/Flashlight.FBX → 
unity basic assets. The project doesn't record where it came from.
- Starter Assets/ → Unity's Starter Assets package.

## Third-party assets (not AI)

UI/Resources/Fonts/Rajdhani-Bold.ttf and Rajdhani-SemiBold.ttf → the Rajdhani font by the Indian Type Foundry,
  under the SIL Open Font License 1.1 (UI/Resources/Fonts/Rajdhani-OFL.txt).  TextMesh Pro/ → Unity's TextMesh Pro essential resources.
