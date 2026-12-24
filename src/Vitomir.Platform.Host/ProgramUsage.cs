// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's command line help (<c>--help</c>): its own switches. The game being played (the default, or <c>--game</c>'s) adds its
/// own after them when its module's start answers <c>--help</c> (<see cref="Hosting.IGameEntry.Run"/>).
/// </summary>
static class ProgramUsage
{
    public const string Usage = """

        vitomir-platform: the Vitomir platform

          --game <id|file>        the game to play: Games\<id>.json beside the program, or a game file (default: classic)
          --oneone <folder>       the 1.1 install whose characters are drawn (default: VTMR_GAME_DIR or C:\Games\VTMR;
                                  --game <folder> is still taken as it). Under --game classic a developer's override: the
                                  game plays from the data --setup imported, else VTMR_GAME_DIR's, else it says to run --setup
          --setup [<step>]        the setup: finds 1.1 (GOG, Steam, the usual folders), checks its files
                                  against the manifest, imports them into <user data>\Imported\vtmr-1.1, lists 1.1's own saves
                                  and finds FFmpeg; a step alone: find, check [--fast], import, saves, import-saves
                                  <SP4[=SP12]>... [--replace], ffmpeg [--install-ffmpeg], status; --from <folder> the install;
                                  move-user-folder <folder|portable> [--keep-old] moves the user folder (vitomir.ini).
                                  shortcut [desktop|startmenu on|off|update]: the launcher's shortcut (alone: both's state).
                                  Exit codes: 0 done, 1 failed, 2 the command line, 3 not the data (each file named), 4 no room,
                                  5 a save not imported, 6 no FFmpeg
          --modules <folder>      a folder of module folders, searched after Modules\ beside the program
          --check-modules         check the modules and the game (manifests, ids, versions, overrides) and exit
          --game classic --headless  1.1, the Classic module, played a frame at a time with no window: --frames <n>
                                  (60) frames of --frame-ms <ms> (33) each for a picture of --size WxH (640x480); the rest is
                                  the module's: --level <1.1 level>, --player, --new-game, --scene, --chronicle, --entrance,
                                  --seed, --no-ai, --no-scripts, --fix, --qol, --digest <file>, --digest-check <file>
          --game classic          1.1 in a window, its things in <user data>\Modules\classic\ and its window's settings
                                  in <user data>\Games\classic\window.json; it takes the players' switches its
                                  module.json declares (--check-modules lists them: --window, --size WxH, --fullscreen, --gpu, ...)
          --developer             developer mode: with the Classic game, every other switch of its module's too, the
                                  harness's and the developer's as the module takes them (--headless, --level, --player,
                                  --ui-click, --menu-steps, --record, --replay-check, ...); with a game that judges its own
                                  command line (the reimagined campaign), its developer's switches in play. Without it such a switch
                                  is refused (exit code 2). It changes nothing in the game
          (with --developer)      the developer window: F10 opens and closes it over the game, which runs
                                  unpaused in the background; --developer-window opens it from the start, --developer-page
                                  <name> on a page
          --graphics-test         with --developer, in a window: the advanced graphics rows drawn in turn where the game
                                  stands (eight seconds each, about two minutes), each step's frame times written to
                                  <user data>\Modules\<game>\Logs\graphics-test-<time>.txt, then the program ends (--no-vsync:
                                  what each costs rather than whether it keeps up with the screen)
          --window, --fullscreen, --borderless, --size WxH
                                  the window of a game played with the program's menus (the reimagined campaign), kept per game in
                                  <user data>\Games\<id>\window.json; borderless full screen at the desktop's size on a first
                                  start (the Classic game's are its module's: --check-modules lists them)
          --centered WxH          a window of that size with no title bar at the centre of the display
          --windowed WxH          a window of that size with a title bar
          --picture WxH           the size the world is drawn at (fitted to the window; the window's own size by default)
          --frame-cap <n>         at most n pictures a second for the run (over the game's window file's framelimit)
          --no-vsync              not waiting for the screen (over the game's window file's vsync)
          --gpu <driver>          the GPU driver (vulkan, direct3d12) of a game played with the program's menus; the
                                  renderer's choice by default
          --quality <preset>      the modern look's quality preset (low, medium, high, ultra, auto); the GPU's by default
          --mute                  no sound
          --streamer              streamer mode for the run: network addresses and ports, the user's folder in paths and
                                  any join code hidden wherever they would show on screen (the setting is each game's)
          --anisotropy <1-16>     the advanced graphics rows for a run, over the settings (anisotropy, ambientOcclusion,
          --ambient-occlusion <off|half|full>   antiAliasing, bloom, sharpen, renderScale, multisample; absent: each look's
          --anti-aliasing <off|fxaa|temporal>   own, the 1.1 look as 1.1 drew it, the modern look its quality preset):
          --bloom <0-100>         anisotropic filtering, ambient occlusion, anti-aliasing, bloom (50 the modern look's own),
          --sharpen <0-100>       sharpening, the world drawn at a share of the picture's size and multisampling; the 1.1
          --render-scale <50-200> look draws all of them (FXAA for fxaa or temporal), the modern look all but
          --multisample <1|2|4|8> multisampling
          --draw-distance <100-400>  the Classic game's world drawn that much further (the far clip and the distance fog
                                  moved out together; the setting drawDistance, absent: 1.1's own)
          --near-distance <m>     the modern look's near cells drawn within that many meters of the eye and the blocks'
                                  far versions beyond, over the quality's own (a developer's: for stills of the far versions)
          --headless-screen pause|controls|graphics <png>
                                  the program's menus drawn over a game played with them (the reimagined campaign) to a picture
                                  (--picture, default 2560x1440): the game played headless for --seconds (1) a tick a frame,
                                  then the menu opened over it with the game held; the game's own switches as for play
          --headless-screen <module>:screens/<name> <png>
                                  a module's screen drawn over black, the game's modules loaded as for play (--screen-data
                                  name=value,... set in its data first)
          --open-screen <id>[,<id>...]
                                  open those screens at the game's start (in play and in a headless run)
          --ui-wait action.slot   with --headless-screen controls: leave that key cell waiting (slot 0 or 1)
          --ui-press <name>       with --ui-wait: then press that key, button or wheel turn into it
          --ui-focus <id>         with --headless-screen: put the focus on that piece
          --ui-scale <s>          with --headless-screen: the interface's scale (0.75 to 1.5)
          --bind action=key[,key] bind an action and save it (as often as wanted; an empty right side unbinds; a key
                                  given to one action is taken off any other, but +key adds the key and shares it:
                                  both actions work it); e.g. --bind "jump=Mouse Right"
          --bindings              list the bindings in force (Escape, the action menu, opens the pause menu, where
                                  Controls remaps every action)
          --log-file <file>       also write the log there
          --log-window            the log in a window of its own, as it is written
        
          --help                  these lines, then the game's own (the default game's, or --game's) when its module has them

        """;
}
