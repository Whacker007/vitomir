# Vitomir SDK

Everything you need to make modules for Vitomir, in two parts. Pick the one that fits what you are making:

- **`Platform\`**: modules of Vitomir's **platform**, written against the platform's API alone (`Vitomir.Platform.Api`): a game
  of your own, or rules, story, dialogue, inventories, screens, text and sound added to one. Its guide is
  `Platform\README.md` and the API reference is `Platform\reference\`; a project template, the API's package and a worked
  example (the tactical test module) are next to them.
- **`Classic\`**: **player modules for the Classic game** (Vitomir's faithful 1.1): textures, models, templates and text as
  data, and code built against the Classic module SDK (`Vitomir.Classic.Sdk`, 1.x). Its guide is `Classic\README.md`, with two
  samples next to it: status bar buttons (code) and the broadsword (a new model, data only).

The two are kept separate on purpose, so a platform module never depends on the Classic game's assemblies by accident. A
platform module whose code references a game's own assemblies must list that game among its manifest's dependencies, or its
build fails and the platform refuses it.

Vitomir is free for noncommercial use, never to be sold, and never shipped with the original game's files (its `LICENSE`). The
templates and samples are free to copy (each says so). A module you make is your own work, published free to everyone, and
never includes the original game's files.
