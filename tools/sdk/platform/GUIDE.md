# The platform SDK (2.0): a module of Vitomir's platform

Vitomir is a platform that games run on as modules. The Classic game (1.1, faithful) is one; a module of yours can be a game
of its own or add to one. A module is a folder with a manifest, its data, and (for a module with code) an assembly written
against the platform's API, `Vitomir.Platform.Api`, and nothing else of Vitomir's. This guide explains how to make one, and what
each of the platform's services is for. The API reference (`reference\index.md`) lists every type and member.

## Make one

1. Install the template, once: `dotnet new install packages\Vitomir.Platform.Templates.<version>.nupkg`.
2. Create a module: `dotnet new vitomir-platform-module -n MyModule --id my-module`.
3. Tell NuGet where the API's package is: put a `nuget.config` next to the project that points to this folder's `packages`
   (the worked example, `samples\Tactical\nuget.config`, has one).
4. Build it: `dotnet build -c Release`. The module folder is laid out in `bin\Release\net10.0\module\`: `module.json`, your
   `Data`, `Interface`, `Language`, `Content` and `Overrides` folders, and your assemblies in `bin\` (never the API's: the
   program has its own).
5. Check it: `vitomir-platform --check-modules --modules bin\Release\net10.0` (the folder that holds the module folder; the
   program is in Vitomir's install) reads its manifest, its references and its data without running it, and lists every
   problem and every preview part it uses.

**The guard.** A module whose code references a game's own assemblies (the Classic game's `Vitomir.Classic`, `Vitomir.Engine`,
`Vitomir.Scripting`, `Vitomir.Classic.Sdk`) must name that game's module (`"classic"`) among its manifest's `dependencies`; the
build fails otherwise, and the loader and the checker refuse it. A platform module is written against the API alone.

## The manifest

```json
{
  "id": "my-module",
  "name": "MyModule",
  "description": "What the module does, for people.",
  "version": "1.0.0",
  "platform": "2.16.0",
  "kind": "rules",
  "dependencies": {},
  "assembly": "bin/MyModule.dll",
  "type": "MyModule.Module",
  "overrides": []
}
```

- `id`: a lowercase letter, then lowercase letters, digits, `_` or `-` (64 at most); it is also the namespace of the module's
  assets (`my-module:story/rules.json`).
- `version`: `major.minor.patch`; your code's `ModuleInfo.Version` must match it, or the loader refuses both.
- `platform`: the API version it was built for. A module is refused, with the reason, when its major version differs from the
  platform's or its minor version is newer.
- `kind`: `rules` (rules and the story's data) or `content` (assets, no rules; never depends on a rules module).
- `dependencies`: the modules it needs, each with the lowest version it accepts (`{"people": "1.2.0"}`: 1.2.0 or any later
  1.x). The platform builds the world with each module after the ones it depends on.
- `assembly` and `type`: its assembly and its `IModule` type, both or neither (neither for a data-only module).
- `overrides`: other modules whose assets it overrides; `switches`: the command-line switches it understands, each with its
  help line; `menus`: `"program"` when its game wants the program's pause menu and Controls page; `entry` (preview): the full
  name of the game's own start in its assembly (an `IGameEntry`), run before the game's modules are loaded so the game reads its
  own command line and says what is loaded.

Every field is read strictly: a misspelled or unknown field is reported, never silently treated as a default.

## The module's code

An `IModule` (the template's `Module` class):

- `Info`: its id, version and the version of its rules' numbers.
- `Configure(ModuleConfigContext)`: reads its files (`context.Assets`: its own with `Own(path)`, another module's by id) and
  finds the platform's services (`context.Services.Find<T>()`, null when the program doesn't offer one). Throw
  `ModuleRefusedException` to refuse to start, with the reason.
- `Register(WorldBuilder)`: adds its component stores, events, services and systems to the world being built.
- `Stamp`: the configuration it settled on, which every trace and save records.

## The services

What the platform gives a module, each in a few lines with a piece of the worked example (`samples\Tactical\`), which uses all
of them. The reference lists every member. A service a module creates is added to the world with `world.Service(x)` (other
modules find it with `world.Services.Find<T>()`); a service the program offers is found in `Configure` with
`context.Services.Find<T>()`, which returns null when the program doesn't offer it, so a module also works headless.

### The world: entities, stores and systems

The world (`World`, `Vitomir.Platform.Core`) is made of entities (`EntityId`) with components, each kind in its own store
(`Store<T>`), and systems (`ISystem`, or a delegate) that run once a tick in their phase (`Phase`: Input, Think, Act, Move,
Contact, Resolve, Perceive, Post), in order within it. A tick is 1/120 of a second (`World.TicksPerSecond`).

```csharp
world.Component<Token>()                                     // a store of the module's own component
     .System(Phase.Resolve, 0, "tactical.board", board.Tick) // its rules, once a tick
     .System(Phase.Post, 0, "tactical.sounds", Sounds);      // presentation after the rest: nothing of the game depends on it

var e = w.Create();
w.Set(e, new Token { X = x, Y = y, Side = side });
ref var token = ref w.Get<Token>(e);
```

Everything a game's rules depend on is in the world, so the world's digest (`IDigestedService` for a service's own part) can
tell two runs apart, and a saved game is simply the world.

### Time

The world's time is a policy (`ITimePolicy`): the default runs fixed ticks, and a game sets its own with `world.UseTime(...)`.
The platform's `RoundsTime` runs ticks in rounds that the game can pause (the tactical module pauses when one token sights another):

```csharp
Time = new RoundsTime(RoundTicks);
world.UseTime(Time);
```

### Lasting names, places and timers

An `EntityId` lasts only while the world runs. Anything a save, a script or another module must find again gets a lasting name
(`PersistentId`, from `PersistentIds`, in the module's own name space). A place (`PlaceScopes`, `PlaceId`) is where things and
timers belong: what is created while inside it belongs to it. `Timers` fire on the world's clock or on a place's clock.

```csharp
var ids = new PersistentIds(w);
var space = ids.Space("tactical:board");
var name = ids.Assign(entity, space);          // and later: ids.Find(name), ids.Of(entity)

timers.On(RestEnds, (w, timer) => { ... });    // what a kind of timer does when it fires
timers.Set(RestEnds, rounds * RoundTicks, (long)name.Packed);
```

### The story

`Story` holds the game's state (numbers and flags by name) and decides what happens when: the module raises triggers
(`story.Raise(new Trigger(kind, place) { Subject = a, Other = b })`), and rules respond to them. The rules can be data
(`StoryRules`, a module's `Data\story\*.json`: on a trigger, if conditions, do effects), with the module's own hooks for what
data can't express (`StoryHooks`: named conditions and effects):

```csharp
Rules = StoryRules.Parse(assets.ReadText(assets.Own("story/rules")), "tactical", "story/rules");
Hooks = new StoryHooks()
    .Condition("tactical:resting", (t, args) => board.Resting(t.Subject))
    .Effect("tactical:rest", (t, args) => board.Rest(board.NameOf(t.Subject), (int)args.Number("rounds", 1)));
Rules.Attach(story, Hooks);
```

`StoryRules.Parse` throws on a file that can't be read, naming the file and the rule; the worked example then refuses to start
(`ModuleRefusedException`), so the player is told why.

### Dialogue

A conversation is a file (`DialogueFile`, a module's `Data\dialogue\*.json`: events made of lines, pauses and replies, each reply
with its conditions and effects on the story's state), played through `Dialogue` on the world's clock:

```csharp
Parley = DialogueFile.Parse(assets.ReadText(assets.Own("dialogue/parley")), "tactical", "dialogue/parley");
dialogue.Start(place, Parley, id, flags: 0, nowMs, new Dictionary<string, EntityId> { ["first"] = a, ["second"] = b });
world.System(Phase.Resolve, 1, "tactical.dialogue", w => dialogue.Step(Ms(w)));
```

### Inventories

`Inventories` holds items in containers. A container has a shape (`ContainerShape`: areas that are grids, lists or slots); the
space an item takes and whether it fits are up to the module's rules (`ContainerRules`); a refused move says why
(`ItemRefusal`).

```csharp
var inventories = Inventories.AddTo(world, places, story, names);
inventories.Rules = new PackRules();                 // a footprint per kind, a weight limit
inventories.Shape(new ContainerShape("tactical:pack", new ContainerArea("pack", AreaKind.Grid, 6, 4)));
inventories.MakeContainer(token, "tactical:pack");
inventories.MakeItem(item, "tactical:sword");
var refused = inventories.Put(item, token);          // ItemRefusal.None when it went in
```

### Orders

A player's request is an order (`Orders`): words for a kind of order, applied at the start of the next tick by the module's own
rule, which can refuse it with a reason. A screen, a test and a network game's players all make requests the same way, so a game
can be replayed from its orders.

```csharp
var orders = Orders.AddTo(world);
orders.On("tactical:rest", (w, order) => { ... return null; /* or why it was refused */ });
orders.Ask("tactical:rest", RestWords(token, 2));
```

### Screens

A screen is a file (`Interface\screens\*.json`: panels, rows, columns, text, buttons, grids, `@id` for text from the module's
tables, and `{name}` for a value it sets), opened through `IScreens`; the module keeps its data up to date and handles its
actions:

```csharp
var screen = screens.Open(assets.Own("screens/board"));
screen.Data.Set("round", rounds.ToString(CultureInfo.InvariantCulture));
screens.Acted += a => { if (a.Screen == screen.Id && a.Name == "rest") ... };
```

### Text

`IStrings` gives the module's text by id, from its `Language\<language>\*.json` tables, with `{name}` filled in:

```csharp
Strings = context.Services.Find<IStrings>();
string said = Strings.Format("tactical.sighting", new Dictionary<string, string> { ["round"] = "3", ... });
```

### Saves

The world is saved along with each module's own sections (`ISaveSection`: a name, a version, and its state as JSON, read back at
its own version or an older one), registered with `ISaves`. The platform's own section holds the world; a module's section holds
whatever it keeps outside the world.

```csharp
world.Services.Find<ISaves>()?.Register(board);   // Board : ISaveSection { Name, Version, Optional, Save(), Load(json, version) }
```

### Sound

`IAudio` plays sounds through the program's output, on a bus (`AudioBus`): a clip of the module's own (`AudioClip`, samples it
generated or loaded) in a `PlayRequest`.

```csharp
Audio?.Play(new PlayRequest(Chime) { Bus = AudioBus.Interface });
```

### The module's files

`context.Assets` reads files by id: a file's id is its module's id and its path under `Data`, `Content` or `Interface`, without
the extension (`assets.Own("story/rules")` is the module's `Data\story\rules.json`, and `assets.Own("screens/board")` is its
`Interface\screens\board.json`). Another module's file is read by its id, and a file under `Overrides\<module>\` (with that
module listed in the manifest's `overrides`) is read instead of that module's own. Two files claiming the same id are reported
as a problem.

## What is marked preview

Some parts carry `[Preview]`: they are the most likely to change. We do our best to keep every part of the API working from one
version to the next, but the platform is young and we can't promise how everything will end up. A removed or changed member
raises the API's major version, so a module built for an older one is refused with a reason rather than failing in strange
ways. The checker lists each preview part a module uses.

## The worked example

`samples\Tactical\` is the platform's tactical test module: tokens on a grid, with time that passes in rounds, written against
the API alone. It uses most of the services above: time in rounds, lasting names and timers, its story as data, a conversation,
a pack each token carries, a screen, its text and a sound. Build it like any module (`dotnet build -c Release`).
