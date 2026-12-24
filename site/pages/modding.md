# Modding

There are two ways to mod Vitomir. **Mods made for the original game** are added on the launcher's **Modules** page and
play as they always did. **Modules for Vitomir itself** are written with the Vitomir
SDK, which is ready to build on as of 2.0: the original game now runs on the same platform that modules are written for.

## The Vitomir SDK

**[Download the Vitomir SDK](https://github.com/Whacker007/vitomir/releases/latest/download/Vitomir-SDK-2.1.0.zip)**
Its `README.md` explains which part is for what. To build a module with code, you need the .NET 10 SDK. The download has
two parts:

- **Classic**, for modules of the original game. The **Vitomir Classic SDK** allows building modules using C# code that
  recognizes the game's events, adds console commands and status bar buttons, and writes custom data in your saves. It
  comes with a template, its guide and two samples: status bar buttons (code), and Vitomir's own broadsword at its four
  levels (rusty, plain, fine and exquisite), in the original game with data alone. A module's code runs only after the
  player agrees to it when adding the module.
- **Platform**, for modules of the Vitomir platform itself, written using only the platform's API. It includes a guide
  to the platform's services (the world, time, the story, dialogue, inventories, orders, screens, text, saves and sound),
  a template, and a worked example: a small turn-based game of tokens on a grid. The API
  [reference](reference/index.html) is also on this site.

### Ready to build on

- **The API is in real use.** The original game runs on the platform's services as its Classic module, and the
  reimagined campaign and the SDK's worked example are built on the same API.
- **Its core is settled.** The parts those games share (the world and its timers, the story, scenes, dialogue,
  inventories, screens, saves and text) are no longer marked as preview, and every one of them is documented in the
  [API reference](reference/index.html).
- **Each download is tested the way you would use it.** For every release, the SDK is unpacked, each sample is built
  from it, and a new module is made from each template and built.
- **Version checks.** A module records which version of the platform's API it was built for. Vitomir refuses one built
  for an incompatible version and says why, instead of failing in strange ways.

The parts still marked as preview are the newest, such as time in rounds, orders, sound and the modern renderer, and
they are the most likely to change. We do our best to keep every part working from one version to the next.

## Mods made for the original game

They run on the Vitomir platform, Age of Redemption included. Add a mod on the launcher's **Modules** page, directly
from a zip file, a folder or the mod's own installer. Each mod can be enabled or disabled, and the page shows which module
takes priority when two of them change the same thing. The [Features](features.md#mods-for-the-original-game) page says how well the best-known mods work.

A module for the original game can also bring **new models** as glTF files (`.glb`). They are used wherever the original
game names a model: on the ground, in a character's hand and in the inventory, following the original game's rules. The
SDK's broadsword sample is an example, made with data files alone.

## What carries forward

Vitomir 1.2 was the modding release for the original game. With 2.0, the original game runs on the rebuilt platform, and
the platform has its own modding interface, which the reimagined campaign is built on. So that nobody is surprised later,
here is what carries forward and what does not.

**Carries forward**

- **Mods made for the original game in its own formats** (textures, models, levels, templates, strings, and scripts in
  a `Codex` folder or a `Codex.nob`) keep working with the original game in later versions of Vitomir. So do
  **patches**.
- **Modules with code, built on the Vitomir Classic SDK 1.x**, keep working as long as the SDK's major version is 1. Anything
  that would break them waits for a new major version, which will be announced one major version ahead. The original
  game stays a module of its own while the platform is rebuilt, so that work is not expected to affect this SDK. That
  is an expectation, not a promise.
- **Modules of the platform itself** (the SDK's Platform part, new in 2.0) record which version of the platform's API
  they were built for, as *Ready to build on* above says. The settled parts are meant to stay as they are; the parts
  marked as preview are the most likely to change.

**Does not carry forward**

- **Nothing made for the original game runs in the reimagined campaign.** It is a new game in all but its story, with
  new levels, models, animations and rules. It is built on the platform's API, so what you learn writing platform
  modules carries over. Modding support for its own parts comes when the campaign does ([What's next](roadmap.md#modding-the-new-game)).

So modding the original game now is a safe investment, and so is learning the platform's API. Modding the reimagined
campaign itself is not possible yet.

## Sharing what you make

You can share modules anywhere, free for everyone, as long as everything in them is yours to share and none of the
original game's files are included. The [FAQ](faq.md#can-i-put-vitomir-on-a-mod-site-or-make-a-module-for-it) and the
[license](license.md) have the details.
