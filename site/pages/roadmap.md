# What's next

**The original game is finished, apart from bugs.** With 2.0, all of *Redemption* plays on Vitomir's new platform: the
whole campaign, network play with the Storyteller, and its best-known mods. From here it gets fixes for what players
report, and the work turns to what comes next. None of what follows has a date: it comes when it is ready.

I have a much grander vision: a reimagined version of the original campaign, which I'm working on. It's
extremely ambitious, to say the least, and I'm learning the limits of my own knowledge and skill, as well as just how
much (or how little) AI can make up for those gaps. It's easily months away at the very best estimate I can give, with
my current life situation, but I'm committed, and I'll try to give semi-quasi-sorta-kinda regular updates on how it's
going. There's more about it below. The eventual goal is for Vitomir to be a true modular platform on which the modules
(games) run, and that others can write content for if they wish. Moon on a stick for sure, but I'm going to give it my
best.

## The original game, finished and looked after

Nothing big is planned for the original game now. What it gets from here:

- **Fixes for the bugs players find.** A [bug report](https://github.com/Whacker007/vitomir/issues) with the launcher's
  bug report package attached is the most useful help there is.
- **Its mods kept working**: Age of Redemption and the others, and modules built on the Vitomir Classic SDK 1.x.
- **A permanent place on the platform.** The original game is the platform's Classic module, and it stays there,
  faithful, whatever is added beside it.

## The reimagined campaign

This is where the work goes now: the story's world rebuilt from new, original art, played in first or third person with
free movement, or by clicking as before.

- **Prague, around 1141**: plausible and prosperous rather than strictly historical, built new from research, Judith
  Bridge and all.
- **New characters and items**: original models, armor and weapons, with natural human movement.
- **New rules** for combat, the disciplines and the powers, tested and tuned in the open.
- A **turn-based**, point-and-click way to play, closer to the tabletop rules, on the same shared art, is still planned
  for later.

New items and people, as rendered while they are made (none of them is in a release yet):

<div class="gallery"><figure class="shot"><img src="assets/media/roadmap-sword.webp" alt="A longsword with a blue and silver grip and a round pommel" width="1200" height="675" loading="lazy"><figcaption>A holy longsword.</figcaption></figure><figure class="shot"><img src="assets/media/roadmap-lantern.webp" alt="A horn lantern, lit, throwing its light on the floor and wall" width="1200" height="918" loading="lazy"><figcaption>A horn lantern, lit.</figcaption></figure><figure class="shot"><img src="assets/media/roadmap-halberd.webp" alt="The head of a halberd: a long spike, an axe blade with gold inlay and a hook" width="800" height="1091" loading="lazy"><figcaption>A halberd, its finest version.</figcaption></figure></div>

<figure class="shot"><img src="assets/media/roadmap-townsfolk.webp" alt="A row of nine townsfolk in medieval dress: tunics, hoods, a guard in mail, monks and nuns" width="1800" height="350" loading="lazy"><figcaption>Townsfolk, each made from the same new bodies and dressed in their own clothes.</figcaption></figure>

<figure class="shot"><img src="assets/media/roadmap-prague-gate.webp" alt="Prague's east gate from outside the walls: two tall stone towers with timber hoardings, the curtain wall and a wooden bridge over the ditch" width="1600" height="903" loading="lazy"><figcaption>Prague's east gate, a work in progress, in Vitomir's modern renderer. The red figures stand in for people.</figcaption></figure>

<figure class="shot"><img src="assets/media/roadmap-prague-gate-inside.webp" alt="The east gate's towers seen from inside the walls, with the wall walk, its stairs and the gate passage" width="1452" height="820" loading="lazy"><figcaption>The same gate from inside the walls.</figcaption></figure>

## The platform underneath

Vitomir is a platform that games run on as modules. The original game is the first, and the reimagined campaign is the
second. The platform is being built to carry much more: very large levels with many characters, modern rendering, new
models and animation, and rules kept outside the engine, where they can be read and changed. Every change can be turned on or off,
singly or together, with the faithful game always there.

## Modding the new game

Modding support for the reimagined campaign comes when the campaign does. It is built on the platform's API, the one the
Vitomir SDK's Platform part is for, so what you learn writing platform modules now carries over. Nothing made for the
original game runs in it: it is a new game in all but its story. [Modding](modding.md#what-carries-forward) says what
carries forward and what does not.

Follow along on [GitHub](https://github.com/Whacker007/vitomir).
