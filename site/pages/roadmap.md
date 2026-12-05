# What's next

Vitomir is the original game, faithfully, with its mods since 1.2. It is also the first thing built on a larger platform, and the rest is
already under way. None of what follows has a date: it comes when it is ready.

Full disclosure: I decided to get this out the door now because the whole original game is implemented and supported,
along with a number of features I wanted in place. It's the holiday season, the holiday sales are on, and I'm hoping
that if enough people see this and it gets some traction, the original game will find a lot of new buyers on GOG and
Steam.

That said, I have a much grander vision: a reimagined version of the original campaign, which I'm working on. It's
extremely ambitious, to say the least, and I'm learning the limits of my own knowledge and skill, as well as just how
much (or how little) AI can make up for those gaps. It's easily months away at the very best estimate I can give, with
my current life situation, but I'm committed, and I'll try to give semi-quasi-sorta-kinda regular updates on how it's
going. There's more about it below. The eventual goal is for Vitomir to be a true modular platform on which the modules
(games) run, and that others can write content for if they wish. Moon on a stick for sure, but I'm going to give it my
best.

## The original game, kept faithful

The original game keeps being looked after: fixes for what players find, and its mods, Age of Redemption among them,
since 1.2.

## A platform for games

Vitomir is a platform that game modules run on: *Redemption* is the first, the **Classic** module. The same platform is
being built to carry much more: very large levels with many characters, modern rendering, new models and animation, and
rules kept outside the engine, where they can be read and changed. Everything is switchable, singly or together, with
the faithful game always there.

## A reimagined campaign

The largest work in progress is a **reimagined campaign**: the story's world rebuilt from new, original art, played in
first or third person with free movement, or by clicking as before.

- **Prague, around 1141**: plausible and prosperous rather than strictly historical, built new from research, Judith
  Bridge and all.
- **New characters and items**: original models, armour and weapons, with natural human movement.
- **New rules** for combat, the disciplines and the powers, tested and tuned in the open.

New items and people, as rendered while they are made (none of them is in 1.0):

<div class="gallery"><figure class="shot"><img src="assets/media/roadmap-sword.webp" alt="A longsword with a blue and silver grip and a round pommel" width="1200" height="675" loading="lazy"><figcaption>A holy longsword.</figcaption></figure><figure class="shot"><img src="assets/media/roadmap-lantern.webp" alt="A horn lantern, lit, throwing its light on the floor and wall" width="1200" height="918" loading="lazy"><figcaption>A horn lantern, lit.</figcaption></figure><figure class="shot"><img src="assets/media/roadmap-halberd.webp" alt="The head of a halberd: a long spike, an axe blade with gold inlay and a hook" width="800" height="1091" loading="lazy"><figcaption>A halberd, its finest version.</figcaption></figure></div>

<figure class="shot"><img src="assets/media/roadmap-townsfolk.webp" alt="A row of nine townsfolk in medieval dress: tunics, hoods, a guard in mail, monks and nuns" width="1800" height="350" loading="lazy"><figcaption>Townsfolk, each made from the same new bodies and dressed in their own clothes.</figcaption></figure>

<figure class="shot"><img src="assets/media/roadmap-prague-gate.webp" alt="Prague's east gate from outside the walls: two tall stone towers with timber hoardings, the curtain wall and a wooden bridge over the ditch" width="1600" height="903" loading="lazy"><figcaption>Prague's east gate, a work in progress, in Vitomir's modern renderer. The red figures stand in for people.</figcaption></figure>

<figure class="shot"><img src="assets/media/roadmap-prague-gate-inside.webp" alt="The east gate's towers seen from inside the walls, with the wall walk, its stairs and the gate passage" width="1452" height="820" loading="lazy"><figcaption>The same gate from inside the walls.</figcaption></figure>

## Modding, now and later

Vitomir 1.2 is the modding release for the original game, and an interim step: the platform underneath will be rebuilt
over the next versions, toward the reimagined campaign above. So that nobody is surprised later, this is what carries
forward and what does not.

**Carries forward**

- **Mods made the original game's way** (textures, models, levels, templates, strings, and scripts in a `Codex` folder
  or a `Codex.nob`) use the original's own formats, and keep working with the original game in later versions of
  Vitomir. So do **patches**.
- **Modules with code, built on the Vitomir Classic SDK 1.x**, keep working while the SDK's major version is 1. Anything
  that would break them waits for a new major version, announced one major version ahead. The original game stays a
  module of its own while the platform is rebuilt, so that work is not expected to touch this SDK; that is an
  expectation, not a promise.

**Does not carry forward**

- **Nothing made for the original game runs in the reimagined campaign.** It is a new game in all but its story, with
  new levels, models, animations and rules, and it will have a modding interface of its own, designed later.

So modding the original game now is a safe investment; modding the new game is not possible yet.

- A **turn-based**, point-and-click way to play, closer to the tabletop rules, on the same shared art, is still planned
  for later.

Follow along on [GitHub](https://github.com/Whacker007/vitomir).
