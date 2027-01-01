# FAQ

## What is Vitomir, in a sentence?

A new engine for *Vampire: The Masquerade – Redemption* that plays the game you own as patch 1.1 did, on today's
Windows, with modern comforts you can turn on or off. See the [features](features.md).

## Do I need to own the game?

Yes. Vitomir is an engine, not the game: it comes with none of the game's files and reads the copy you own. Vitomir
supports the [GOG](https://www.gog.com/en/game/vampire_the_masquerade_redemption) and
[Steam](https://store.steampowered.com/app/559680) releases (version 1.1).

## Steam or GOG: does it matter?

No. Both are version 1.1 and both work; Setup finds either by itself.

## What about my old CD copy?

A disc install patched to 1.1 can be imported, with a warning, but it is not supported: the store releases are the ones
Vitomir is checked against.

## Is my copy of the game changed?

Never. Setup only reads your copy and imports what it needs into your user folder. Everything Vitomir makes, it keeps
there.

## Windows warns about Vitomir. Is it safe?

Windows warns about any new program that is not signed, and Vitomir is not (see the next question). Choose **More info**,
then **Run anyway**. Download Vitomir only from its [releases page](https://github.com/Whacker007/vitomir/releases); a copy
from anywhere else is not this project's, and its source is all there for anyone to read.

## Why is there no installer?

Because a zip is all Vitomir needs: it installs nothing in Windows, keeps everything in its own folder and your user
folder (shortcuts and FFmpeg only if you ask for them), and is removed by deleting those folders. An installer that Windows trusts would also need a code-signing certificate,
which costs a yearly fee, and Vitomir is a free hobby project made by one person: that is not a cost it can carry for
now. If Vitomir grows enough for a signed installer to make sense, it will be looked at again.

## Where are my saves?

In your user folder, `%LOCALAPPDATA%\Vitomir` unless you chose another. The launcher's **Folders** page opens it, and
can move it, or make Vitomir portable so the folder travels with it.

## Can I play my old saves from the original game?

Yes: Setup's saves section lists the saves it finds in your copy of the game and brings across the ones you choose.

## Why can't I unzip it into Program Files, or the game's folder?

Windows does not let programs in Program Files keep their own files beside them, and a store may change or delete files
in the game's folder when it updates, checks or uninstalls the game, taking Vitomir with them. Any folder of your own,
such as `C:\Games\Vitomir`, is fine.

## There are no movies.

The movies need FFmpeg, which Vitomir does not ship. Setup can install it for you. The upscaled versions are optional, on
the launcher's **Movies** page. Be aware that on a PC without serious hardware (even a moderate dedicated graphics
card), making the upscaled movies can take an extremely long time: days, even. It is up to you whether that is worth the
time, the storage space and the processing.

## Will Vitomir play mods made for the original game?

Yes, for the most part: texture packs, models, sounds, interface art, fan chronicles and mods' scripts are added as
player modules from the launcher's **Modules** page, straight from a zip or the mod's own installer. Changes a mod makes
to the original game's program are not run. In short, *Neural Redemption* and *Age of Redemption* work fully, and
*Crimson Edition*'s files work, and Vitomir does itself what its program changes were for. The
[Features](features.md#mods-for-the-original-game) page has the details.

## Why won't Vitomir allow a 7z or RAR archive as a .nob?

Because a game reads its archives differently from the way you unpack a download. The game reads many small files, in
no set order, all the time it runs. A zip compresses each file on its own, so any one of them can be read straight away.
7-Zip and RAR usually pack their files into one compressed stream (a "solid" archive), and to reach a file in the middle
the whole stream has to be unpacked from the start. That suits a download you unpack once, and makes a poor archive to
play from. The original game's own `.nob` files are zips too.

So Vitomir takes any valid zip, however it is compressed, and says plainly when a `.nob` is really a 7z or a RAR. To make
one again in 7-Zip, choose *Archive format* **zip** (and, if you like, *Compression level* **Store**, which the original
game reads too). A mod that comes as a 7z or RAR download is fine: unpack it with 7-Zip and add the folder on the
Modules page. (A self-extracting `.exe` made by 7-Zip or WinRAR can be added as it is: Vitomir reads the files out of it
without running it.)

## My character is stuck on a corner or a step. What do I do?

Click to move a short way past the spot: a click finds its own path around what is in the way, and you can continue from
there. Characters get caught on some edges, steps and corners in the original game too, and Vitomir keeps its movement as
it was. It shows most in driving mode, where the keys push straight ahead. Companions can be caught the same way: we
kept the game's own AI as it was, to keep the original experience. See [Known limitations](features.md#known-limitations).

## How do I host a network game for friends over the internet?

Host from the game's multiplayer menu. Vitomir asks your router to open its port by itself, and the log says the outside
address your friends type. Allow `vitomir-platform.exe` through Windows' firewall when it asks. Everyone needs the same
Vitomir release (and an unmodified GOG or Steam copy for the original game's files). Multiplayer hasn't been tested
extensively yet, so issues may crop up: save often.

When the router won't open the port, forward **UDP port 4994** to your PC in the router's own page. When your internet
provider shares one address among many customers (the log says so), no forward can reach you: all of you join one free
overlay network such as Tailscale or ZeroTier, and the host gives that network's address instead.

## I stream. Will my address show?

Not with **Streamer Mode** enabled (the last setting on the Fixes page in Options): it hides every network address, your user name and join
details wherever text is on screen. Passwords are always starred.

## Something went wrong. How do I report it?

On the launcher's **About** page, click **Make Bug Report…** and then **Make Package**. Open a
[bug report](https://github.com/Whacker007/vitomir/issues), say what you did and what happened, and attach the zip file it made.
Your user name, your computer's name and network addresses are removed from it, and the README.txt inside lists everything it
holds.

## Is Vitomir official?

No. It is an unofficial fan project, not affiliated with or endorsed by the owners of *Vampire: The Masquerade* or of
*Redemption*.

## Will it run on Linux, a Mac or the Steam Deck?

Not officially. Vitomir is made and tested on Windows only: there is no Linux or Mac machine to test it on, and a
release nobody has tested is not one to offer. Much of it is already written to be portable, so this may change; if you
try it elsewhere, reports are welcome.

## Can I play with a controller?

Since 2.2.0, yes, if you set it up. The original game was made for the keyboard and mouse and uses a lot of both, so
nothing on a controller is bound until you bind it on the key page (Options, keybinds, then **controller**). The rows at
the foot of the key list give a stick to the cursor, the camera or walking; whatever you bind to Act or Cast clicks the
menus too, and the d-pad can step through them and the game's own panes once you bind Menu Up, Down, Left and Right. A
cell can hold a pair of buttons (`Pad LB+A`) or a long press (`Hold Y`), and Game Menu puts the game menu on a button, as Escape does.
While you play with the sticks the cursor sits in the middle of the view, so Act acts on what you are facing. Sets of bindings can be saved
and loaded with **saved bindings**, one kind for the keyboard and one for a controller. The original game's controls don't all
map neatly onto a pad, so expect to keep the mouse within reach.

## Does Vitomir change how the game plays?

Not unless you ask it to. The rules and the story are the original game's. The [quality-of-life](features.md) settings,
which are on by default, change how you control the game, not its outcomes; the Fixes, which change the game's own
quirks, are off until you turn them on.

## Can I play a network game with people on the original game?

No: everyone in a game needs Vitomir, the same release, and an unmodified GOG or Steam copy. The original game's matchmaking
service (WON) is long gone anyway; Vitomir's hosting needs no server.

## Is it only in English?

Vitomir reads the GOG and Steam releases, which are the English game.

## What are the future plans?

See [What's next](roadmap.md).

## Can I put Vitomir on a mod site, or make a module for it?

Please don't upload Vitomir itself anywhere: link to its [GitHub page](https://github.com/Whacker007/vitomir), its one
official home. Modules that run on Vitomir (texture packs, models, sounds, chronicles) may be shared anywhere, free to
everyone, as long as everything in them is yours to share. Someone else's mod, turned into a module, is still theirs: ask
its author before sharing it. Nothing of the original game's files may ever be shared with Vitomir or with a module. The
[license](license.md) says it all in plain words.

## Can I stream or make videos of it?

Yes, monetized or not. That is what Streamer Mode is for.

## This is AI slop!

\*sigh\* No. This is a labor of love that I've sunk hundreds of hours into. Yes, AI helped: in fact this would not be
possible without it. I've been fairly open about what my core skills are and where AI has helped. When it comes to
writing code, anyone who doesn't use AI these days is hamstringing themselves, in my opinion. It's absolutely a force
multiplier, and it can fill in skill gaps and extend what a person is able to do. That said, it is very much a
double-edged sword: many are using it as a low-effort, throw-it-at-the-wall-until-something-sticks cash grab, or rushing
to replace skilled labor in areas where it just isn't ready yet. The genie is out of the bottle, so to speak, and yes, I
used it and will keep using it to help me. But I make a very concerted and serious effort to use it ethically in
everything I do, Vitomir included.

## Can I help?

Yes: [bug reports](https://github.com/Whacker007/vitomir/issues) with the launcher's details are the most useful thing.
Contributions to the code will be opened up to everyone eventually. Writing code isn't my primary technical skill set
(though I'm decent at it), and until recently I had never done any game programming or heavy development work, so I ask
for some patience as I keep learning.

## Why the name?

It plays on VTMR, the game's usual abbreviation, and Vitomir is a real Slavic given name, fitting a story that begins in
Prague and central Europe.
