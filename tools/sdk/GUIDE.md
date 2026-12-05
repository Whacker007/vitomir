# Vitomir Classic SDK

Vitomir runs the base game (Vampire: The Masquerade - Redemption, from your own copy) as its Classic game, and takes **player
modules** on top of it: data (textures, models, levels, scenes, strings), buttons bound to Vitomir's actions, and, with this
SDK, **code**. A module with code is a small C# library built against `Vitomir.Classic.Sdk`, in a module folder beside its
`module.json` and its data.

This download has:

| | |
|---|---|
| `packages\Vitomir.Classic.Sdk.<version>.nupkg` | the SDK: what your code is built against |
| `packages\Vitomir.Templates.<version>.nupkg` | the template: `dotnet new vitomir-module` |
| `samples\StatusBarButtons\` | a sample module: two buttons on the status bar |
| `README.md` | this guide |

## What you need

- The free [.NET 10 SDK](https://dotnet.microsoft.com/download) and any editor (Visual Studio Community, VS Code, Rider).
- Vitomir 1.2.0 or later, and the game it plays.

## A module in five steps

1. Tell .NET where the SDK's packages are, once (the folder you unpacked this download in):

   ```
   dotnet nuget add source "<this folder>\packages" -n vitomir-sdk
   ```

2. Install the template, once:

   ```
   dotnet new install "<this folder>\packages\Vitomir.Templates.<version>.nupkg"
   ```

3. Make a module:

   ```
   dotnet new vitomir-module -n MyMod --id my-mod
   ```

   `-n` is the project's and the code's name; `--id` is the module's id (lower-case letters, digits and `-`, starting with a
   letter), which Vitomir knows it by.

4. Build it:

   ```
   cd MyMod
   dotnet build -c Release
   ```

   The build lays out the module folder Vitomir imports in `bin\Release\net10.0\module\`: `module.json`, your `Data\` folder
   (if you have one) and `bin\` with your assembly. The SDK's own assembly is never put there: the game has its own.

5. Add it: in the launcher, **Modules**, **Add from a folder**, and choose that `module` folder. The launcher asks before it
   takes code (code runs with your rights on your PC). Or from a command prompt:

   ```
   vitomir-platform --setup module-add "<the module folder>" --allow-code
   ```

   Start the game: your module's log lines are in the game's log, marked with its id.

After a change, build again and add the folder again (the launcher updates the module in place).

## The module's code

Your module has one class that implements `IClassicMod`. Vitomir makes one when the game starts and calls its `Load`, once,
with an `IClassicSdk`. Everything your code does goes through it:

| `IClassicSdk` | |
|---|---|
| `ModuleId`, `Version`, `ModuleFolder` | your module's id, the SDK version the game provides, your module's folder (read only) |
| `Log(line)` | a line in the game's log, marked with your module's id |
| `Events` | `RunStarted(game)`, `RunEnded()`, `LevelLoaded(game)`, `Tick(game)` (each frame of play) |
| `Actions.Register(name, run)` | an interface action your code does, which any module can bind a button to |
| `Commands.Register(name, help, run)` | a developer console command (start the game with `--developer`, press `~`) |
| `Interface.AddStatusBarButton(button)` | a button on the status bar (below) |
| `SaveData.Register(version, save, load)` | your module's own block in each save (below) |
| `Game` | the game being played (`IGame`), or null between runs |

`IGame` gives the level's name, whether it is a network game, the character being steered, the party, the level's things
(`IThing`: id, template, name, position, character or not, health, blood, dead or not, in the world or not), a thing by its id,
and `Message(text)` for the message box.

A handler that throws is said in the log and left out for the rest of that run; the game goes on. A module whose `Load` throws
is not loaded, and the log says why.

### Buttons on the status bar

```csharp
sdk.Interface.AddStatusBarButton(new StatusBarButton("myOpenVault", "open-vault", StatusBarLayout.SinglePlayer,
    X: 2, Y: 10, Width: 22, Height: 28, Picture: "myVault.tga") { Pressed = "myVaultDown.tga", Hint = "Vault" });
```

The bar is 640 wide, with `Y` measured up from its bottom edge (as 1.1's own layouts measure it: the map button is at 114, 10).
A network game's bar is laid out differently (its portrait is where the single-player bar's party orders are), so a button names
the layout it goes on; add it twice for both. Its pictures are your module's (32-bit `.tga` in `Data\ui\Materials\`), drawn over
the bar's own artwork. Its action is one of Vitomir's (`open-advancement`, `open-vault`, `open-map`, `open-inventory`,
`open-disciplines`, `open-quests`, `open-character-sheet`, `stance-attack`, `stance-neutral`, `stance-defense`, `regroup`,
`disperse`, `quick-use-1` to `quick-use-5`, `save`, `load`, `escape-menu`) or one a module's code registers. A button never
replaces one of the bar's own. The sample `StatusBarButtons` does exactly this.

### Actions of your own

```csharp
sdk.Actions.Register("my-mod-heal", game => { /* ... */ return "healed"; });
```

An action your code registers must also be declared in your `module.json`, so Vitomir can check bindings to it without running
anything:

```json
"provides": { "actions": { "my-mod-heal": { "words": "heals the party", "rules": true } } }
```

### Your block in a save

```csharp
sdk.SaveData.Register(1, game => JsonSerializer.Serialize(state), (game, version, text) => state = JsonSerializer.Deserialize<State>(text)!);
```

Each save asks for your block (text, up to a million characters; null or empty for none) and keeps it beside the save's own
parts; loading that save gives it back, with the version of your format it was written under, before the run's `RunStarted`.

## `module.json`

```json
{
  "id": "my-mod",
  "name": "My Mod",
  "version": "1.0.0",
  "game": "classic",
  "author": "you",
  "description": "What it does, in a line.",
  "code": { "assembly": "bin/MyMod.dll", "type": "MyMod.Mod", "sdk": "1.0.0" }
}
```

`code.sdk` is the SDK version you built against: the game loads your code when its own SDK has the same major version and is not
older. Other fields a module may have (`dependencies`, `loadAfter`, `incompatible`, `actions`, `saves`, `chronicle`, `provides`)
are in Vitomir's player modules guide.

## Rules worth knowing

- **Code runs with your rights on your PC**, like any program you start. Vitomir asks before it takes a module's code; share
  modules only from people you trust, and say so when you publish yours.
- **A module with code is a rules module**: everybody in a network game needs the same one, and saves name it.
- **Harmony is not supported** (yet): a module carrying `0Harmony.dll` is refused. If the SDK lacks something your module
  needs, ask for it on Vitomir's issues page; that is how the SDK grows.
- **The sample and the template are yours to copy** (MIT No Attribution, unlike the rest of Vitomir): a module you make from
  them is your own work. Publishing it still follows Vitomir's licence, below: a module is **free to everyone**.
- **Only your own work**, or work whose owners let you share it, and never the original game's files: see Vitomir's licence
  (`LICENSE`), section *Where Vitomir Comes From*, on publishing modules.

## Versions

The SDK has its own version (`SdkVersion.Current`). Within a major version, members are only ever added; a member that will
go is marked obsolete one major version before. Anything not yet settled is marked experimental.

The SDK's version is not Vitomir's. Vitomir's changes with every release; the SDK's changes only when what your code is built
against changes, so its major version tells you whether your module still loads. Which Vitomir releases each SDK version works
with:

| SDK | Vitomir |
|---|---|
| 1.x | 1.2.0 and later |

## What carries forward

Vitomir is being rebuilt underneath, over its next versions, toward a platform for a new game built on 1.1's campaign. What you
make for the base game is not lost to that work:

- **Mods made the 1.1 way** (textures, models, levels, templates, strings, and scripts in a `Codex` folder or a `Codex.nob`) use
  1.1's own formats, and keep working with the base game in later versions of Vitomir. So do **patches** (a `Patches` folder that
  changes part of a file).
- **Modules with code built on this SDK, 1.x,** keep working for as long as the SDK's major version is 1: anything that would break
  them waits for a new major version, announced one major version ahead. The base game stays a module of its own while the
  platform is rebuilt beneath the new game, so that work is not expected to touch this SDK; that is an expectation, not a promise.

What does not carry forward:

- **Nothing made for the base game runs in the new game.** It is built on the platform, with new levels, models, animations and
  rules, and it will have a modding interface of its own, designed later; nothing in this SDK is a preview of it.
- **The platform's own module interface**, under this SDK, is not offered to modders, and will change a great deal.

So modding the base game now is a safe investment; modding the new game is not possible yet.
