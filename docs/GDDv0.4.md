\# Untitled Christmas Tree Game

\*\*Game Design Document, v0.4 (3-Week Scope)\*\*



---



\## 1. Overview



\### High Concept

A cozy physics sandbox where you play a North Pole elf turning a single fallen evergreen into the village's big, glowing Christmas tree. Stand the log up, stick branches on it, hang wobbly decorations, then flip the switch for a lights-on finale.



\### Pitch

\*"Build the tree. Decorate the tree. Turn on the tree."\*



\### Quick Facts

| | |

|---|---|

| \*\*Genre\*\* | Physics sandbox / casual |

| \*\*Mode\*\* | Singleplayer (co-op is a stretch goal, see section 9) |

| \*\*Platform\*\* | PC |

| \*\*Camera\*\* | First-person |

| \*\*Session length\*\* | 15-30 minutes to a finished tree |

| \*\*Dev time\*\* | 3 weeks |

| \*\*Team\*\* | Solo |



\### Target Experience

Relaxing, funny and satisfying. The player should enjoy picking things up and sticking them on the tree even before there is a goal, and feel proud at the finale.



---



\## 2. Story \& Setting



\### Premise

Deep in a snowy corner of the North Pole, a small group of Christmas elves has been handed an unusually important job. The village's traditional Christmas tree is no longer suitable for the annual celebrations. Luckily, the elves have found an enormous fallen evergreen in the nearby forest.



There's just one problem: it's currently nothing more than a log.



With Christmas approaching, the elves must turn it into a spectacular centrepiece. They have an assortment of branches, decorations and questionable construction equipment. Time to get to work.



\### How the Story Maps to Gameplay

| Story element | Game implementation |

|---|---|

| Player | A Christmas elf |

| Setting | Snowy forest clearing near an elf village |

| The tree | Enormous fallen evergreen |

| Supply crates | Elf-provided construction supplies |

| Ladder / boost | "Questionable construction equipment" |

| Finale | The village's Christmas tree lighting |

| Co-op (stretch) | More elves joining the project |



No new gameplay systems are needed. The story is framing only.



\### Story Delivery (keep it cheap)

\- No cutscenes, no dialogue system, no voice acting.

\- One short intro text card at the start of the game.

\- A pinned note or sign on the first supply crate acts as the tutorial prompt, in the elves' voice.

\- Tone is warm, silly and lighthearted. Elves are enthusiastic and slightly under-equipped.



\### Player Character

\- A small, stylised elf.

\- First-person perspective, so the model is only visible in hands, shadows and (in a stretch co-op build) to other players.

\- Festive work clothing (hat, gloves, a tool belt). In first person this mostly means visible gloved hands and sleeves.

\- Cosmetic variations (hat or colour swaps) are a \*\*stretch\*\* item and only matter once co-op exists.



\### Environment: A Place With Personality

One environment, kept small, but dressed so it feels like somewhere:



| Detail | Cost | Notes |

|---|---|---|

| Distant village silhouette | Very low | Backdrop mesh or skybox layer with a few lit windows |

| Warm lanterns around the clearing | Low | A handful of emissive props plus 1-3 real lights; they also give the scene a warm focal glow |

| Snow-covered supply crates | Low | Reuse the crate model with a snow-cap material variant |

| Small elf workshop in the background | Low-medium | A single static, non-interactive building |

| Footprints in the snow | Medium | Only if time allows: a footstep decal trail behind the player. Cut first if behind |



\*\*Finale tie-in:\*\* when the tree lights up, the lanterns and distant village windows glow brighter in the same sweep, so it feels like the whole village is celebrating. This reuses the existing light-up trigger.



---



\## 3. Design Rules for a 3-Week Project



These exist to keep the project finishable. If a feature breaks one, it gets cut.



1\. \*\*One core verb:\*\* \*grab, carry, attach.\* Everything is built from this.

2\. \*\*Attached means stable.\*\* Once something is attached to the tree, it stops being a full physics object. Only loose items are real physics.

3\. \*\*Fixed attach points.\*\* No free-form attachment anywhere on the tree surface. Pre-placed sockets only.

4\. \*\*No failure states.\*\* Nothing breaks, nothing is lost, nothing needs saving.

5\. \*\*Reuse everything.\*\* One branch model with a few variants, one socket system, one grab system.

6\. \*\*Ship the loop first, polish second.\*\* A playable build must exist by the end of Week 1.



---



\## 4. Pillars



| Pillar | Promise |

|---|---|

| \*\*BUILD\*\* | Raise the log and attach branches until it looks like a tree. |

| \*\*DECORATE\*\* | Hang decorations anywhere there's a socket. |

| \*\*CELEBRATE\*\* | A lights-on moment that feels like a reward. |



---



\## 5. Gameplay Loop



\*\*Moment-to-moment:\*\* grab, carry, attach, step back, admire.



\*\*Full session:\*\*

1\. Start in a snowy clearing with a fallen log.

2\. Stand the log up to make the trunk.

3\. Grab branches from supply crates and attach them to trunk sockets.

4\. Grab decorations from supply crates and hang them on branch sockets.

5\. Place the star on top.

6\. Pull the big switch. Lights on, music, camera pull-back.



\*\*Order is flexible\*\* after the trunk is up. Decorating a half-built tree is fine.



---



\## 6. Tree Construction



\### The Trunk

\- The log starts lying on the ground.

\- A single interaction (hold to lift) stands it upright. This is a scripted animation, not a physics challenge. It's the opening beat and teaches the grab input.



\### Branches

\- The trunk has \*\*pre-placed branch sockets\*\* arranged in tiers (e.g. 5 tiers, 4-6 sockets per tier, narrower toward the top).

\- Branches come in \*\*3 sizes\*\* (large, medium, small) with foliage built into the model. There is no separate foliage system.

\- Larger branches fit lower tiers, smaller ones fit higher tiers. Socket size tags enforce this so the tree always ends up cone-shaped.

\- Held branch near a valid socket: socket highlights, branch ghosts into place, release to attach.

\- Attached branches are locked in place with a small visual wobble on attach (animation only, not physics).

\- Branches can be detached and moved. Nothing is permanent.



\### Reaching the Top

\- Tree height is capped so the player can reach everything with a \*\*simple ladder or a "boost" jump pad\*\*. No scaffolding, no lifts.



---



\## 7. Decoration System



\### Decoration Types (MVP: 4)

| Type | Behaviour |

|---|---|

| \*\*Baubles\*\* | Snap to branch sockets, hang and swing slightly (pendulum animation). 4-5 colour variants. |

| \*\*Fairy lights\*\* | Pre-made short strings (e.g. 8 bulbs). Snap onto a branch tier socket and follow its shape. They glow on finale. |

| \*\*Presents\*\* | Free physics objects placed around the base. Can be stacked. |

| \*\*Star topper\*\* | Single socket at the top. Required for the finale. |



\### Rules

\- Decoration sockets are pre-placed on branch models (several per branch).

\- Attached decorations are \*\*non-physics\*\* with a canned sway animation that reacts when the tree is bumped.

\- Loose decorations (before attaching, or dropped) are normal physics objects, so throwing and dropping is still fun.

\- Dropped items never despawn. They can always be picked up again.



\### Cut Decorations (not in MVP)

Tinsel, garlands, ribbons, candy canes, bells and novelty items. These need draped or hooked behaviour and are the biggest risk to the schedule. Candy canes and bells are "easy add" candidates if time remains, since they reuse bauble sockets.



---



\## 8. The Finale: "Lights On"



\- A switch or lever near the tree is only usable once the \*\*star is placed\*\*.

\- Sequence (about 15 seconds, all scripted):

&nbsp; 1. Fairy lights and bauble glow ripple from the base up to the star. Lanterns and village windows brighten in the same sweep.

&nbsp; 2. Star lights up.

&nbsp; 3. Music swells and snow intensifies.

&nbsp; 4. Camera pulls back slowly for a hero shot, then returns control to the player.

\- After the finale the player can keep decorating or quit. A screenshot key covers photo mode.



---



\## 9. Scope



\### MVP (must ship in 3 weeks)

\- First-person movement, grab, carry, throw

\- Log stand-up interaction

\- Trunk with tiered branch sockets and 3 branch sizes

\- Baubles, fairy lights, presents, star topper

\- Supply crates (infinite spawn) for each item type

\- Ladder or boost for reaching high sockets

\- Lights-on finale with music and snow

\- Basic menu, pause, quit

\- One environment (snowy clearing) with the cheap personality props from section 2

\- Intro text card and a note on the first crate as tutorial prompt



\### Stretch (only if MVP is complete and stable)

In priority order:

1\. Footprints in the snow

2\. Candy canes and bells (reuse bauble sockets)

3\. Extra bauble variants and colours

4\. Simple unlock/challenge list ("hang 20 baubles")

5\. \*\*2-player co-op\*\* (see note below), plus elf hat/colour cosmetics

6\. Photo mode with free camera



\### Explicitly Cut

\- Progression and unlock systems

\- Free-form attachment anywhere on the tree

\- Structural simulation (sagging, toppling)

\- Tinsel, garlands, ribbons

\- Save/load

\- Multiple environments, weather cycles, day/night

\- Cutscenes, dialogue, voiced characters

\- 3-4 player support



\### A Note on Co-op

Networked physics is the single biggest risk to a 3-week timeline. Co-op is a \*\*stretch goal\*\*, not a pillar. To keep the door open:

\- Keep all gameplay state in simple data (which sockets are filled with which item) so it could be synced cheaply later.

\- Keep attached objects non-physics, which is also good for networking.

\- Don't build anything that assumes a single player is the only one touching objects.



If Week 3 arrives and the MVP is not locked, co-op is dropped without discussion.



---



\## 10. Schedule



\### Week 1: Core Interaction and Tree Skeleton

\- Player controller, grab/carry/throw

\- Socket system (highlight, snap, attach, detach)

\- Log stand-up interaction

\- Trunk with branch sockets, 3 branch sizes (placeholder art is fine)

\- Supply crate that spawns branches

\- \*\*Milestone:\*\* a playable build where you can stand a log up and build a bare branched tree.



\### Week 2: Decorations and Finale

\- Baubles, fairy lights, presents, star

\- Decoration sockets on branches

\- Supply crates for each decoration type

\- Reach solution (ladder or boost)

\- Lights-on sequence

\- \*\*Milestone:\*\* a full loop from log to lit tree, even if ugly.



\### Week 3: Polish and Ship

\- Replace placeholder art, lighting pass, snow, skybox

\- Environment dressing: village silhouette, lanterns, snowy crates, workshop (footprints only if time)

\- Music, SFX (pickup, attach, bauble clink, switch, finale)

\- Menu, pause, settings (volume, mouse sensitivity)

\- Bug fixing, playtesting, build and upload

\- Stretch features only if all of the above is done by midweek

\- \*\*Milestone:\*\* a shippable build.



\### Cut Triggers

\- End of Week 1 and the core grab/socket feel isn't good: drop fairy lights and presents, keep baubles and star only.

\- Midweek 2 and the finale isn't started: simplify to a single light-up toggle plus music.

\- Start of Week 3 and the MVP isn't playable end-to-end: no polish, no stretch, fix the loop.



---



\## 11. Risks



| Risk | Mitigation |

|---|---|

| Grab/carry feels floaty or frustrating | Build it first, tune it all of Week 1. Generous grab radius, snap assist. |

| Physics jitter on held or stacked items | Keep held items lightly simplified, freeze presents once settled. |

| Fairy lights are hard to make follow branches | Use fixed pre-shaped strings per socket instead of simulated rope. |

| Art takes too long | Low-poly or stylised style, shared materials, few unique models. |

| Scope creep | Rule 1: if it isn't in the MVP list, it waits. |



---



\## 12. Decisions Locked for v0.4



\- First-person camera, playing a small stylised elf

\- North Pole setting with story kept to framing only (no cutscenes or dialogue)

\- Low-poly stylised art

\- Singleplayer first, co-op only as a stretch

\- No save system

\- Pre-placed sockets only



\## 13. Definition of Done



The game is done when a new player can start it, understand what to do with no tutorial text beyond a few prompts, build and decorate a tree in about 20 minutes, hit the switch, and want to take a screenshot.

