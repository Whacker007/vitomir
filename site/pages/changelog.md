# Changes

## 1.0.1

A hotfix for what players found in the first week.

- **Things in the camera's way** (issue 5): the see-through no longer fades props in a conversation, a cutscene or a
  camera path, where the shot is the designers' own; never fades what a character carries; and never fades what stands
  right beside the character the camera is on. So Christof's bed in the convent's morning conversation is there again,
  and he no longer floats over it.
- **Something put in a character's hand during a conversation is drawn** (issue 5): the Amulet of Saint Jude Christof
  holds out to Anezka after the mines was hidden with his sword when the conversation began; as in the original, a new
  thing in the hand is shown.
- **The Storyteller's head walks** (issue 4): put on the ground with the right button in the Storyteller's seat, the
  head is steered as in the original, and a click on the ground now walks it there with the camera following. It
  could not be moved at all.
- **The launcher's module list** no longer fails now and then on Windows when its order is changed several times in a
  row ("Access to the path is denied"): the save is tried again while Windows briefly holds the file.
- **The zip unpacks straight into the folder you choose** (no `Vitomir` folder inside it any more). To update, unzip it
  into your Vitomir folder, such as `C:\Games\Vitomir`, and let it replace the files; your saves, settings and imported
  game are kept. 1.0.0's zip had a folder of its own, so unzipping it into `C:\Games\Vitomir` made a second one inside.
- **Keep Swivel Lock** (the quality-of-life switch that was *Relock After Menus*): the swivel lock now comes back on
  after conversations, cutscenes, level changes and loads too, not only after menus.

## 1.0.0

The first public release: the original game, faithfully, on a modern PC.

- The whole of *Redemption* at patch 1.1, the single-player story, multiplayer and the Storyteller.
- Widescreen at any resolution, or the original 4:3; Direct3D 12 or Vulkan.
- The Fixes (off by default), the quality-of-life switches (on by default) and the repairs (always on): see
  [Features](features.md).
- The launcher: Setup imports your Steam or GOG copy and your old saves; player modules; upscaled movies; your user
  folder anywhere, or portable.
- Network games over the internet, with the router opened by itself where it can, and streamer mode.
