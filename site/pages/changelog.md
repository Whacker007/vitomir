# Changes

## 2.2.0

Controllers, saved sets of key bindings, keys that more than one thing can share, a fix for packs' scripts and one for the
network game's portrait, as players asked on GitHub. The release is also smaller and compiled ahead of time.

### Gameplay

- **Gamepads and joysticks** ([issue #21](https://github.com/Whacker007/vitomir/issues/21)). Nothing on a controller is
  bound until you bind it: the **controller** button on the key page switches each command to two cells for a controller,
  beside the three for keys, and a button, a stick pushed one way, a trigger or a joystick's hat goes in a cell like a key.
  The title at the top of the page says which you are looking at, **keyboard bindings** or **controller bindings**. A stick counts
  once it is pushed past the dead zone. What you bind to Act or Cast also clicks the menus. Plugging one in or out while you
  play is fine.
  - **A stick for each job.** The rows at the foot of the key list give a stick to the cursor, the camera (turn and tilt,
    either way inverted if you like) or walking the character you control, with the cursor's and the camera's speed and the
    dead zone. A stick does one job, so giving it one takes it from another. **Cursor Hold**, held, lends the camera stick
    to the cursor, so one stick can do both. **Speed by Push**, off until you turn it on, makes the camera turn faster the
    further you push and the character run when the stick is pushed far; off, a stick turns at the full speed you chose and
    walks, and Run runs.
  - **Button combos and long presses** (asked for in [issue #21](https://github.com/Whacker007/vitomir/issues/21)). A
    cell can hold two buttons, one held while the other is pressed (`Pad LB+A`), or one button held a moment (`Hold Y`),
    each a binding of its own: Y can open the inventory when tapped and the character sheet when held, and a shoulder
    button can make a second layer of commands on the face buttons. To bind one, hold the buttons and let go; the key
    page's **Long Press** row sets how long a hold is.
  - **The game menu on a button.** Bind **Game Menu** (Start, say) and it does what Escape does: opens the menu, or backs
    out of what is open. Escape still always does.
  - **Aiming from the middle.** While you play with the sticks, the cursor sits in the middle of the view, as the swivel
    lock holds it, and what you bind to Act acts on what the camera is turned to. Move the mouse and the cursor is the
    mouse's again; hold Cursor Hold to move it with a stick.
  - **The d-pad through the menus.** Bind Menu Up, Down, Left and Right (the new group at the end of the list) and they put
    the cursor on the next button, row or cell that way: in every menu, on a conversation's replies, and on the game's own
    panes (the inventory, the character sheet, the disciplines, the quests, a shop, a document); Act clicks it.
  - **Your controller's own names.** A PlayStation pad's cells say Cross, Circle, L1 and R2, a Nintendo pad's B, A, ZL and
    Plus, where they are on that pad.
  - **A different controller.** Your bindings name the buttons by where they are, so another pad of the same kind just
    works. A pad of another kind gets your bindings on its buttons in the same places, and the game says so once and asks
    you to check them. A joystick is known by its make, so it keeps its bindings whatever order they are plugged in. A
    bound button the controller plugged in doesn't have shows red on the key page as `<missing>`, with the reason at the
    foot of the page.
- **A different keyboard.** Windows doesn't say which keys a keyboard has, so the key page's new **Number Pad** row lets you
  say there isn't one: bindings on number pad keys then show red as `<missing>`. When a keyboard your bindings weren't made
  with is plugged in, the game says so as it starts and asks you to check them; **Keyboard Warning** on the key page turns
  that off.
- **Saved bindings** (suggested in [issue #21](https://github.com/Whacker007/vitomir/issues/21)). The key page's **saved
  bindings** button keeps the keyboard's bindings and the controller's apart, each in a file of its own kind, as many sets
  as you like under names you give them: save the page as a new set, load one onto the page (OK keeps it), or delete one.
  The files are in the `Layouts` folder beside your settings, and can be copied to another player.
- **A key can do more than one thing** ([issue #22](https://github.com/Whacker007/vitomir/issues/22)). The key page binds
  a key another command has without asking, unless the two undo each other (turning left and right, two clicks on one
  button, a quick save and a quick load, and the like). A shared key is marked with a `*`, and the line at the foot of the
  page says what else is on it. Before, giving a key to a second command took it from the first: putting Space on Pause
  took it off Skip Line, and Space no longer skipped lines.
- **Stop has a key of its own.** In the original game Space both skips a line of a conversation and stops the character
  you control. They are now two commands, Skip Line and Stop, both on Space, so nothing changes until you move one.
  Before, moving Skip Line took the stop with it and left Space stopping nothing.
- **The key page's hints** say what each command does in a plain sentence, and two commands' names now read like the
  rest: **Zoom In** and **Defense Stance**.
- **The network game's portrait** ([issue #20](https://github.com/Whacker007/vitomir/issues/20)) shows its health, blood
  and frenzy bars, which were drawn under the head, and no sliver of the world above the head.
- **A pack's scripts that look around the place now find what they look for** ([issue
  #23](https://github.com/Whacker007/vitomir/issues/23)). The original game lets a script walk through everything in the
  place starting from the place itself, and Vitomir didn't have that start, so such a script found nothing. The DiabloPak's
  creatures are the case that showed it: its Fallen now flee when one of theirs dies, its shamans raise them again, and its
  Hidden and Scavengers have their tricks back.

### Smaller and quicker to start

- **A rare hang as the game starts is fixed.** Two parts of the program could each wait for the other while loading the
  scripting runtime, and the game then never got past the start. It loads those libraries first now.
- **The release is compiled ahead of time**, so the programs have less to compile as they start.
- **About a quarter smaller to download**: each module carried a second copy of the .NET runtime, 81 MB of it, in every
  release since 1.0.0. They now share the program's.

### For modules (the SDK)

The platform API is 2.17.0. All additions; nothing was removed or changed, so modules built for 2.0 keep working.

- **Controllers in the neutral input**: `ControlDown`, `ControlUp`, `ControlAxis`, `ControlAdded` and `ControlRemoved`
  events, with `LoopControl`'s numbers for a gamepad's buttons, sticks and triggers and a joystick's buttons, axes and hats;
  and what is plugged in (`IControllers`, `LoopController`): each controller's kind of pad, name, make and the inputs it has;
  and the keyboards by name (`IKeyboards`, `LoopKeyboard`).
- **A level's moving parts**: doors, lids, wheels and the like, moved on the world's ticks, their states kept and saved
  (`LevelMovers`, `SpaceMover`), solid where they are (`MovingSpace`), and routes kept off a shut way (`ShutWays`).
- **A loading screen for a game's start** (`GameStart.Loading`, `GameLoading`, `ILoadingSteps`): the window and a bar up
  while the game is built.
- **A save written on a worker** (`ISaves.WriteSoon`), and a texture's pixels let go and read again
  (`TextureImage.ReleasePixels`).

## 2.1.0

A fix for Age of Redemption's guns, a few additions to the developer window, and more for modules to use. The Classic
game's own code is unchanged apart from the fix.

### Gameplay

- **Age of Redemption's automatic weapons fire their bursts again**
  ([issue #19](https://github.com/Whacker007/vitomir/issues/19)). Its soldiers with guns fired once and then stood frozen
  in the aim. A gun's script reads the bullet it has just fired to find the gun's rate of fire. The original game keeps a
  destroyed object readable until it is deleted at its next turn, but Vitomir forgot it at once, so the gun fell back to one
  round a second and its burst stalled. Scripts can now read what they have just destroyed until then, as in the
  original, in every module.

### The developer window (`--developer`)

- **The Program page says where a frame goes:** how long it waits for the GPU, the draws in view, the frame's parts on the
  processor, and, with **Measure** (or `--measure-frame` from the command line), each stage of the modern look's next frame
  timed on its own. It also shows how often the light probes were lit again.
- **A row can take a line of typed text**, a row can have a key of its own, and a page can be opened with its typing
  begun.

### For modules (the SDK)

All additions; nothing was removed or changed, so modules built for 2.0 keep working.

- **The light a level gives at a point**, for a game's own rules (how well a character is seen, say): `ISpace.Sky`, a
  `SpaceSky` with the open sky above, the sky seen sideways through openings, and the sun's bounce, from the level's light
  probes; and each fixture's lights (`SpaceFixture.Lights`, `SpaceLight`) and how much of its light each of its states
  gives (`SpaceFixture.ShareOf`).
- **Screens:** `IScreensOver.Typing` (a line of text is being typed) and `IScreensOver.Modal` (a screen over the game takes
  every event).
- **The developer window:** text rows (`DeveloperText`), rows with their own keys (`DeveloperKey`), and
  `IDeveloperPages.Type` to open a page with a row's typing begun.
- **`IPictureLook.MeasureFrame`**, a picture look's own frame measured for the Program page.

## 2.0.1

Fixes for what players reported after 2.0.0, most of them in the Storyteller's seat, and a list for keeping things off the
Storyteller's object list.

### The Storyteller

- **The object list lists the original game's templates exactly as the original does.** 2.0.0 also listed about a hundred
  that the original leaves out, among them the claws, bites and fists that creatures fight with, the wolves a vampire turns
  into (which stood still when placed), and many of the original game's own entries a second time under the other heading. A
  module's own templates are still listed by what they are, so a module's creatures and items all show.
- **You can keep templates off the object list:** the first time you take the Storyteller's seat, Vitomir creates
  `storyteller-hidden.txt`, with instructions, in the `Modules\classic\` folder of your user folder
  (`%LOCALAPPDATA%\Vitomir` unless you moved it). Each line hides a template, or every template that matches a pattern
  such as `Zombie_*`; `SAVE*` hides the save points, for example. A `!` in front of a name brings back what an earlier
  line hid. Changes take effect the next time you take the seat. The chronicle's short list is never shortened. A module
  can keep its own templates off too.
- **The object list shows every template the original game lists**, whatever its name: a module whose templates' names
  all start with an underscore (as DoomPack's do) had none of them listed. The rows are sorted and shown in lower case, as
  in the original, and the box under the list shows the chosen template's description.
- **The Talk / Neutral / Enemy button shows the mode the character is in**, on the bar and on the actor pane, and it
  changes as soon as you click it.
- **The bar's pane buttons show which panes are open.** A button could stay pressed after its pane had been closed.
- **The actor list's scroll bar can be dragged.** The save and load lists' sliders can now be grabbed wherever they are,
  too.
- **The advancement screen can be finished from the Storyteller's seat.** Its Revert and OK buttons were hidden under the
  Storyteller's bar.

### Gameplay

- **Holding the mouse button keeps attacking on the computer hosting a network game**, with *Auto Repeat Attack* ticked
  on the Controls screen. The host's character had stopped after one attack.
- **A character the Storyteller controls in another location keeps firing an automatic weapon** while the button is held.
- **Player Setup shows your character again** in the portrait window with the default interface layout.
- **The character on the character screens can be turned and zoomed:** drag it with the left mouse button, use the wheel
  to zoom in to the face or out for a character too large for the window, and click the middle button to put it back. In a
  widescreen window the whole character is now shown.
- **The first start on several screens joined into one** (NVIDIA Surround, AMD Eyefinity) opens a borderless window the
  size of one screen in the middle, instead of full screen across all of them. Choose another mode on the Display screen
  or with Alt+Enter, and Vitomir keeps it.
- **Games played with the platform's own menus have a Display page** in the pause menu: the window mode and resolution,
  as the original game's Display screen offers them.

### Mods and modding

- **A module can keep its own templates off the Storyteller's object list** with `"storytellerHide"` in its
  `module.json`, in the same form as the player's list. The player's list is read last, so the player's lines decide.

## 2.0.0

This is the platform release. The original game now runs entirely on Vitomir's own platform, the foundation that later
games and modules will be built on, and it plays exactly as it did before. Your saves, settings, imported game files and
modules from 1.0 through 1.2 carry over. This release also adds new graphics options, a developer window for modders and
level makers, and the first SDK for writing modules for the platform itself.

### The platform

- **The original game is now the Classic module of Vitomir's platform.** Everything underneath was rebuilt on the
  platform's services (the world, time, the story, dialogue, inventories, saves, sound, screens and network play) and
  checked against the original at every step: the recorded play sessions, the story's scenes and the saves all come out
  the same.
- **Make Bug Report…** on the launcher's About page creates a single zip file to attach to a bug report. It holds a report
  on your computer and Vitomir's settings, the five most recent logs of each kind and, if you choose, your most recent
  save. Your user name, your computer's name and network addresses are removed from every file, and a README inside lists
  everything it holds. The packages are kept in a Bug Reports folder in your user folder, and one can be copied to your
  desktop. The log bundle from a network game (`/bundle`) has the same details removed.
- **Streamer Mode is now saved with each game's other settings** in your user folder. If you had it enabled, it stays
  enabled.
- **Clearer wording** in the launcher, the Fixes page and the menu tips. Each fix's hint now says what the original v1.1
  game does when the fix is disabled. When you cancel an import or adding a module, the message says that the files copied
  so far are kept and which button resumes it, and the launcher names each button it asks you to click. The user folder's
  usual location is now called the **default location**, and the launcher's buttons, checkboxes and headings read as
  labels in Title Case: **Use Default Location**, **Add Module…**, **Skip Opening Movies**.
- **Less work for the processor in busy areas.** Character shadows, and the poses and lighting of animated characters,
  are now calculated on the graphics card, and the remaining work is spread across the processor's cores. None of this
  changes how the game plays.

### Graphics

- **Advanced Graphical Settings.** The **Advanced** button is back on the Display screen and opens a page of new settings:
  anisotropic filtering, multisampling, FXAA, sharpening, render scale, ambient occlusion, bloom and draw distance (up to
  400%, so distant streets come out of the haze). Each setting is a drop-down list with the original game's value marked
  **(Default)**, and changes take effect immediately, so each one can be tried before you keep it.
- **The Display screen's lists are renamed** to **Display Mode** (Window, Borderless Window, Borderless Full Screen, Full
  Screen) and **Resolution**.

### Mods and modding

- **A module can bring its own models** as glTF files (`.glb`). They are used wherever the original game names a model: on
  the ground, in a character's hand and in the inventory, following the original game's rules.
- **The Vitomir SDK** is now one download in two parts. **Classic** is the Classic SDK as it shipped with 1.2, now with a
  second sample: Vitomir's own broadsword at its four quality levels (rusty, plain, fine and exquisite), made for the
  original game with data files alone. **Platform** is for modules of the platform itself, with an API reference, a guide
  to the platform's services, a template and a worked example. See the [Modding](modding.md) page.
- **Remove Old Program Files…** on the launcher's Folders page. Unzipping a new version over an old one leaves behind
  files the new version no longer uses. This finds them, listing only files that exactly match what an earlier release
  shipped and that this version does not use, and removes them after you confirm. Any other file in the Vitomir folder is
  left untouched.
- **The rules file now lives in your user folder** (`%LOCALAPPDATA%\Vitomir\Modules\classic\rules.cfg`). It is created on
  the first start with every rule listed and commented out. Nothing in the Vitomir program folder is read as a setting
  anymore. If you changed the old copy in the Vitomir folder, your changes are carried over the first time 2.0 starts.
- **A module that uses another module's code must list it as a dependency.** Vitomir refuses a module that does not, and
  says why, so a module cannot break when the other one changes underneath it.

### For modders and level makers

- **A developer window.** Check **Developer Mode** at the bottom of the launcher's About page, or start Vitomir with
  `--developer`, then press **F10** (it can be changed on the Keys screen like any other key). The window shows frame
  times, the draw distance and fog, and overlays drawn in the world. It has an inspector for whatever is under the
  pointer, the original game's console cheats as buttons, and capture pins (**Shift+F12**, or `note <text>` in the
  console) that save a screenshot along with where it was taken, so you can come back to it. A save made in developer mode
  is marked as one, and the main menu and the in-game menu show *(developer mode enabled)* under their last item.

### Multiplayer and the Storyteller

- **The Storyteller's six keys** (GitHub #12): in the Storyteller's seat, A, O, V, L and S open or close the actor,
  object, controls, location and scene panes, and P presses Possess, as in the original game.
- **Network game keys can be changed** on the Keys screen, under *The Chat Line* and *The Storyteller*. With driving
  enabled, A and S drive in the seat, as W and D do.
- **Typing in the chat line no longer moves your character** or the camera.

### Fixes

- **Characters no longer stop taking orders hours into a game** (GitHub #13, the likeliest cause). Over a long session the
  game's clock and the characters' own clocks drifted apart, so an action could seem to last far longer than it did. The
  game now keeps a single clock, in whole milliseconds, as the original does. When a character is busy and cannot take an
  order, the game now says why.
- **Every part of a model is drawn** in the character screen's portrait and the party portraits (GitHub #12). Parts that
  are see-through by design were left out, so some mods' bodies or clothing, and the wraith, had missing pieces.
- **A level's opening camera flight no longer shows your character through a gap in a wall** (the Old Town's stable).
- **Items no longer overlap in the pack or disappear from it** (GitHub #16). Handing an item to a companion whose pack and
  hand were full left a hidden copy of it with them: it showed on top of their items wherever you put it, and moved or
  disappeared as either pack was rearranged. A save that has such a copy is corrected when it loads. With the pack full
  and an item on the cursor, Shift + right-click to equip used to drop the item it took off onto the pack's first item; it
  is now refused instead. And when a full pack is rearranged, which in the original game could leave an item hidden for
  good, the pack is now left as it was if everything cannot fit.
- **An item keeps one size everywhere** (GitHub #15). The quick-use slots drew items narrower than the pack does, and the
  red-outlined image under the pointer was wider again, so an item changed shape as it moved between them. Items are now
  drawn the same way in the quick-use slots, the pack, the equipment slots and on the cursor.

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
- **A copy of the original game with a mod installed into it** can be added as that mod, and a mod that ran from the original
  game's `-user` folder is found there.
- **Any valid zip is a `.nob`** (issue 9), whatever program made it and whatever compression method it uses: stored (no
  compression), Deflate, Deflate64, BZip2, LZMA or PPMd. 7-Zip and RAR format archives are not taken as game archives,
  and the launcher says so; the [FAQ](faq.md#why-wont-vitomir-allow-a-7z-or-rar-archive-as-a.nob) says why.
- **Patches**: a module can change part of a file instead of replacing all of it (templates, scenes, camera paths,
  strings, the game's tables and its keyed text files), so two mods can change different parts of the same file.
- **Which module wins**: the Modules page shows, file by file or entry by entry, which module's version is used when
  more than one changes the same thing.
- **More of what mods carry works now**: a mod's own string table (`_name.nls`), character packs' lists in multiplayer,
  color-mapped textures, and files a mod's scripts read. Mac and Windows litter in a pack (`__MACOSX`, `.DS_Store`,
  `Thumbs.db`) is passed over. A texture that is missing or unreadable is a warning, not a refusal.

### Writing mods with code

- **The Vitomir Classic SDK 1.0**: build a module using C# code that recognizes the game's events, adds console commands
  and status bar buttons, and writes custom data in your saves. It comes with a template and a sample, from the
  [Modding](modding.md) page. A module's code runs only after you agree to it when you add the module in the launcher.
  [What's next](roadmap.md) says what carries forward.

### Fixes

- **Upscaled movies are no longer zoomed in** (issue 7): the Best and Fast versions are drawn at the original movies' size.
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
- **Keep Swivel Lock** (the quality-of-life setting that was *Relock After Menus*): the swivel lock now comes back on
  after conversations, cutscenes, level changes and loads too, not only after menus.

## 1.0.0

The first public release: the original game, faithfully, on a modern PC.

- The whole of *Redemption* at patch 1.1, the single-player story, multiplayer and the Storyteller.
- Widescreen at any resolution, or the original 4:3; Direct3D 12 or Vulkan.
- The Fixes (off by default), the quality-of-life settings (on by default) and the repairs (always on): see
  [Features](features.md).
- The launcher: Setup imports your Steam or GOG copy and your old saves; player modules; upscaled movies; your user
  folder anywhere, or portable.
- Network games over the internet, with the router opened by itself where it can, and streamer mode.
