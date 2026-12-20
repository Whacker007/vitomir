# The tactical module (the platform SDK's worked example)

A small game of tokens on a grid, with time that passes in rounds that can pause: the platform's third reference game, next to
the Classic game and the Reimagined one, written against the platform's API alone. Read it alongside the guide
(`..\..\README.md`):

- `TacticalModule.cs`: the module (`IModule`): its configuration, then what it registers: lasting names, places and timers,
  its time in rounds (the platform's `RoundsTime` policy), the story's rules as data with its own hooks, a conversation, a pack
  per token (an inventory with its own rules), the orders a player gives, its screen, its text and a sound.
- `Board.cs`: the board's rules: where tokens stand, what each one sees, and when a round ends.
- `module.json`: its manifest. `Data\story\rules.json`: the story as data; `Data\dialogue\parley.json`: the conversation;
  `Interface\screens\board.json`: its screen; `Language\en\tactical.json`: its text.

Build it with `dotnet build -c Release`; the module folder is then `bin\Release\net10.0\module\`. Check it with
`vitomir-platform --check-modules --modules bin\Release\net10.0`: it lists the module, any problem, and the preview parts of
the API it uses. None of the program's games lists it, so the program doesn't start it; in Vitomir's own repository its tests
run it headless.

It is Vitomir's own code, under the Vitomir Licence (the SDK's `LICENSE`), as its files say: read it, learn from it, and build
on its patterns. The template your own module starts from is free to copy (MIT No Attribution).
