# Changes

## 1.2.0

The modding release: the original game's mods, including Age of Redemption, play on Vitomir, and a small Vitomir SDK is
now available for writing new modules with code. It is called 1.2 rather than 1.1 so it is not confused with the original
game's own patch 1.1.

### Mods for the original game

- **Age of Redemption plays.** Its scripts, rules, strings and dialogue run as the mod intends, single player and its
  cooperative chronicle. Add it on the Modules page straight from its installer (`AgeOfRedemption2017.msi`); its own
  `Vampire_aor.exe` is not needed (nothing the mod uses is in it: its changes are a no-CD crack and the name of its saves
  folder).
- **Mods' scripts run** (issue 1): a mod's `Codex` folder or `Codex.nob` is used over the original game's scripts, in
  your load order. Each script is checked before it runs: one that reaches for the network, other programs or threads is
  refused by name, and what it reads and writes stays inside its own module's folders.
- **Installers are read without being run**: a Windows Installer package (`.msi`), a cabinet (`.cab`), or a
  self-extracting zip, 7-Zip or RAR. Vitomir unpacks the files and runs nothing. An installer it cannot read (e.g. Inno
  Setup) is refused with a note on how to get the files out. The Add a module dialog now lists installers too.
- **A copy of the original game with a mod installed into it** can be added as that mod, and a mod that ran from 1.1's
  `-user` folder is found there.
- **Any valid zip is a `.nob`** (issue 9), whatever program made it and whatever compression method it uses: stored (no
  compression), Deflate, Deflate64, BZip2, LZMA or PPMd. 7-Zip and RAR format archives are not taken as game archives,
  and the launcher says so; the [FAQ](faq.md#why-wont-vitomir-allow-a-7z-or-rar-archive-as-a.nob) says why.
- **Patches**: a module can change part of a file instead of replacing all of it (templates, scenes, camera paths,
  strings, the game's tables and its keyed text files), so two mods can change different parts of the same file.
- **Which module wins**: the Modules page shows, file by file or entry by entry, which module's version is used when
  more than one changes the same thing.
- **More of what mods carry works now**: a mod's own string table (`_name.nls`), character packs' lists in multiplayer,
  colour-mapped textures, and files a mod's scripts read. Mac and Windows litter in a pack (`__MACOSX`, `.DS_Store`,
  `Thumbs.db`) is passed over. A texture that is missing or unreadable is a warning, not a refusal.

### Writing mods with code

- **The Vitomir Classic SDK 1.0**: build a module using C# code that recognises the game's events, adds console commands
  and status bar buttons, and writes custom data in your saves. It comes with a template and a sample, from the
  [Modding](modding.md) page. A module's code runs only after you agree to it when you add the module in the launcher.
  [What's next](roadmap.md) says what carries forward.

### Fixes

- **Upscaled movies are no longer zoomed in** (issue 7): the Best and Fast versions are drawn at the original's size.
- **The Storyteller's bar and panes make their sounds** (issue 8).
- **VSync and a frame limit** (issue 2), on the launcher's Play page, and the console's `framerate 1` shows the frame
  rate line as the original does.
- **A character fed on is let go at once** when the feeder dies at the neck (issue 10); it could stand frozen until the
  feed's time ran out.
- **Multiplayer: no more sliding in the talk pose** after a chat line or an emote. A walk now cuts them, as in the
  original.
- **Multiplayer with Age of Redemption: the host's game no longer ends at certain exits** (a mod's effect starting
  another effect as a place was entered).
- **Multiplayer: a cutscene after the whole game travels now finishes.** The host could be left in the cutscene with no
  way out (Age of Redemption's convent).
- Several fixes to the original game's rules that mods rely on: a character a script sets below one point of health
  dies; a thing being removed can still be found by its scripts; a carried item's script answers its triggers after a
  load; a fallen companion taken to another place still lies there.

To update, unzip the new release into your Vitomir folder and let it replace the files. Your saves, settings, imported
game and modules are kept.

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
