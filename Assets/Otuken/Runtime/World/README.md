# Otuken.World

Maps and the field: layout grids, terrain height function, craters, scenery and grass, lighting and sky, runtime nav mesh, hero and prop models (glTFast). Implements IWorldQuery, IModelLibrary, IHeroVisual.

Models: `Assets/Otuken/Resources/Otuken/Models/<key>.glb.bytes`, raw glTF binaries copied from the Godot game and
loaded at run time by `ModelLibrary` through glTFast (the `.bytes` extension makes Unity import them as TextAssets,
so glTFast's editor importer never touches them). Heroes: albasti, alp, asena, erlik, mergen, sulmus, tepegoz,
umay; bozkurt, ulgen, sahmaran and kam have no model yet and keep the capsule rig. Props cow, horse and hut are in
the same folder but `PropBuilder` still builds those from primitives. Origins in `THIRD_PARTY.md`.
