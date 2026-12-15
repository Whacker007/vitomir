# The broadsword: a sample module with a new model

Vitomir's own broadsword in the Classic game: the rusty, plain, fine and exquisite broadswords are the new design (the
Vitomir-items repository's `sword_x01`) in a character's hand, lying on the floor and in the inventory. Their rules are
1.1's; the silver, holy, dread and flaming broadswords and the torch sword keep 1.1's model until their own designs are
made. A player module with data only, no code.

- `module.json`: the module's manifest.
- `Data\3d\models\vbsword_<level>.glb`: each level's model, a glTF 2.0 binary: its triangles, its coordinates and its
  sockets (`socket_grip` where the hand holds it), no pictures. Next to each, `vbsword_<level>.json` says how the 1.1 look
  uses it (below).
- `Data\3d\materials\vbsword_<level>.tga`: its texture, 512 square. A model's material is the file with its own name, as a
  1.1 model's is.
- `Data\ui\Icons\vbsword<Level>Icon.tga` and `..._R.tga`: its inventory icon (64 x 128, the artwork in the bottom-left
  54 x 96, as 1.1's are) and its picture under the pointer (54 x 96, a red edge).
- `Data\Patches\misc\Templates\darkAges\`: the templates' changes, only the lines that change: each level's `MODEL` (the
  thing on the floor), `WEAPON_MODEL` (in the hand) and `ICON`; the other broadswords are pointed back to 1.1's broadsword,
  which they would otherwise inherit from the plain one, their parent.
- `make_assets.py`: builds the models, textures and icons from the items' files
  (`python make_assets.py <Vitomir-items>\assets\weapons\sword_x01 Data`; needs Pillow and NumPy).

**A model of your own** (the guide's *A new model*): put its `.glb` under `Data\3d\models\` and name it where 1.1 names a
model. `MODEL = mything.glb` places it as a thing in the world. `WEAPON_MODEL = mything` puts it in every hand: where 1.1 asks
for `mything_<skeleton>.nod` and there is none, the game puts the glTF in that skeleton's hand the way 1.1 put its own copy of a
similar weapon there. Its `.json` says how:

```json
{
  "unitsPerMetre": 72,
  "scale": 1.33,
  "ground": "flat",
  "held": { "like": "broadSword", "ground": "swordBroad.nod", "grip": [0.15, -28, 3.45], "along": [0, 1, 0], "up": [0, 0, 1] }
}
```

- `unitsPerMetre`: 1.1's units per glTF meter (72, the levels' scale).
- `scale`: how much larger than life. 1.1's weapons are a third larger than life, so this sword is drawn at 1.1's length
  (1.33), at its own true thickness: a real blade is a few millimeters thick, so held edge-on to the camera it is a hairline,
  which multisampling on the Advanced Graphical Settings page draws whole. `stretch` (not used here) would draw it thicker
  along its own axes: `[1, 1, 3]` is three times along its +Z, the whole model alike.
- `ground`: `flat` lays it on its back, its +Y along the floor (a sword); `upright` stands it on its +Y (the default).
- `held.like`: the 1.1 weapon whose place in the hand it takes (`broadSword`: `broadSword_0.nod` and the others, one per
  skeleton). A skeleton that 1.1 has no copy for holds nothing, as with 1.1's own weapon.
- `held.ground`: that weapon's model as a thing (`swordBroad.nod`), the frame the grip is given in. Each held copy is the
  same shape rotated, moved and sometimes scaled for its body; the game works out how, and holds the new model the same way.
- `held.grip`, `along`, `up`: where your `socket_grip` goes in that frame, and which way its +Y (along the blade) and +Z
  (out of its flat side) point there. `vitomir-tools --model-profile swordBroad.nod` prints a model's shape slice by slice to
  help find them.

The sample is free to copy (MIT No Attribution, its `LICENSE`); the broadsword's model, texture and icons are Vitomir's
own work, under the Vitomir Licence 1.0 as the items are. Publishing a module still follows Vitomir's license: free to
everyone, your own work, never the original game's files.
