# Game Design Document


Working title: Stranded - Exploration Game

Play it: https://fastct01.github.io/Gamedevproject/

Engine: Unity 6000.3.26f1 (Unity 6.3), Universal Render Pipeline

Platform: web browser (WebGL), mouse and keyboard

Length: about one hour 

Each section first describes what is in the game now. Ideas that are not built yet are listed separately at the
end of the section.


## 1. Overview

### Pitch

You landed on a dark alien planet at dusk. Your oxygen is running out, creatures guard the land around the
wreck,. Explore, solve physical puzzles, find the parts your ship is
missing and get it running again.

### Design pillars (required)

1. Pressure. Oxygen works as a timer for the whole run. Every trip away from the ship is a risk you choose to take.
2. Hands-on puzzles. You solve puzzles by moving real objects, such as weights onto plates and mirrors into a
   beam. There are no menus or minigames.
3. Light is both help and danger. The flashlight helps you see, but it shows creatures where you are. Night
   vision lets you see without being seen, but its battery runs down.
4. A safe base. The ship is the only place where you refill oxygen and heal. Every trip starts and ends there.

### Core loop (required)

1. Leave the ship with a full tank.
2. Explore an area, avoiding or fighting its creature.
3. Solve the area's puzzle to earn an item, a refill or a ship part.
4. Get back to the ship before your oxygen runs out. Refill, heal and fit any part you found.
5. Repeat until the ship works.


## 2. Story and setting

Premise: your ship has landed on an unknown planet. It is missing parts and has no power.

Time of day: The game setting is dark all the time

Tone: lonely, tense and quiet. A cold blue and purple, landscape of rock and glowing crystals, with the warm
amber light of the ship as the one familiar place.


## 3. Player

### Movement (modified)

Walk and look: first-person, with WASD and the mouse.

Sprint: Shift. About 1.5 times walking speed. It uses stamina and makes oxygen run out 1.5 times faster.

Jump: Space. Under a low ceiling you only jump as high as there is room, so you don't hit your head.

Crouch: C turns it on or off. You move at half speed and fit under low things. You only stand up again if
there is room above your head.

Stamina: sprinting uses it, and it comes back when you stop.

Fall damage: long falls hurt.

Ladders: walk into the ladder in the ship to climb it. W goes up, S goes down and Space lets go.

Not built yet, still thinking:

Dodge roll: a quick sidestep to get out of a creature's charge.

### Picking up and moving objects

Pick up: right-click or E on a small object.

Throw: left-click while you hold an object.

Rotate: R turns the object you hold, or the one you look at, by 45 degrees.

Push and pull: hold right-click on a heavy object.

Movable blocks are orange, so you can tell what can be moved.


## 4. Survival

Oxygen: a full tank lasts about 5 minutes outside. Sprinting uses it faster. Stand in a blue refill circle, like the one at the ship, to fill up again. A warning appears when it
gets low, and the run ends if it runs out.

Health: creatures and long falls hurt you, and you heal inside the ship. The run ends at zero.

Restart: when you die or run out of oxygen, press R (or use the pause menu) to start again. Progress resets.

Night: it is dark from the start. Away from lights you can barely see the ground without the flashlight.

Flashlight: F turns it on and off, with a quiet click. It lights the way, but the Stalker hunts by your light.

Night vision: N turns it on and off. It gives a brighter green view and runs on a battery. A full battery lasts
about 45 seconds and does not charge back up. You start with one battery, and you can pick up two spare ones in
the ship's entrance bay (see section 5), so a whole run has about 2 minutes and 15 seconds of night vision. Once
the last battery is flat, night vision stays off.

Not decided yet:

Electricity: gear would use power and recharge at the ship. This may be cut, because the oxygen timer already
gives the run its pressure.

More creatures over time: the number of creatures would rise as the oxygen runs down.


## 5. Gear and items

### Inventory

Hotbar: 3 slots. Keys 1, 2 and 3 choose a slot.

Inventory screen: Tab opens it. You can drag items between slots. The MAP tab shows the map (see Map in section 10).

Ship parts, such as the power gear, go in a separate Collectables list and don't take a hotbar slot.

Oxygen canisters have their own counter, so you can carry several and pick one up even when the hotbar is
full.

### Gear

Blaster: the reward for the Lightwell puzzle. It fires a bolt. Each hit does 25 damage and briefly stuns a
creature, so 4 hits kill a Stalker. Killed creatures come back after 25 to 45 seconds, depending on the type.
Loose objects get knocked away.

Grenades: found in a crate in the Stalker's area. You can carry up to 5. A dotted arc and a landing ring help
you aim (added after playtest 1), and the ring turns red when a creature is inside it. One grenade kills a
Stalker or a Skitter. A Brute needs two.

Flashlight: you have it from the start. It is not a hotbar item and never takes a slot, so the hotbar starts
empty. While the blaster or grenades are in your right hand, the flashlight moves to your left hand.

Not built yet:

Stun grenade or stun gun: stuns a creature without killing it.

some different type of weapon 

upgrades for the blaster

 more to think 


### Consumables

Oxygen canister: press Q to use one. It fills your tank and stops it draining for 2 minutes. You can carry up to
3. One lies on the ground between the ship and the Lightwell, one is guarded by the Brute and one is on the
ship's upper walkway.

Night vision battery: two spare batteries hang on a rack on the left wall of the ship's entrance bay, as you walk
in. Right-click or press E to take one. Each battery is one more full charge, about 45 seconds of night vision.
When the battery in use runs flat, the next one goes in by itself, and a message tells you how many are left.

Not built yet:

Energy boost: restores electricity, if electricity stays in the game.

Health kit: restores health away from the ship.

Dropping items from the inventory.


## 6. Creatures

Each creature guards its own area and never leaves it, so the map reads as a set of dangerous zones around a safe
centre.

Stalker (red)

Where: to the right of the ship.

What it does: chases you only while you are in its area with the flashlight on. It loses you a few seconds
after the light goes off. It is faster than walking and slower than sprinting.

How to deal with it: turn off the light, sprint away, hit it 4 times with the blaster, or use 1 grenade.

normal monster 

Skitters (small and green, a pair)

Where: the far-left corner.

What they do: fast and weak. After each bite they dart away, then come back.

How to deal with them: 2 blaster hits each, or 1 grenade.

Brute (big and purple)

Where: the far-right corner, guarding an oxygen canister.

What it does: slow and very tough. It senses you up close even in the dark. It glows bright before it charges
in a straight line, faster than you can sprint.

How to deal with it: step aside when it charges, and use 2 or more grenades.


## 7. World

### Layout

One open map around the shuo enclosed by mountinatins and rocks
### The ship

The crashed ship is your base. It is where you start, refill oxygen, heal and fit the parts you find.

Sliding door: a metal double door. Its two panels slide apart when you come near from either side.

Upper walkways: two wide walkways run high up along the side walls, joined by a bridge at the back.

Power source column: a gap between two cylinders in the middle of the back wall, with a blinking POWER SOURCE
MISSING sign. Nothing in the game gives you a power source yet.


## 8. Puzzles (modified)

When you walk into a puzzle's area, a clue card appears. It shows the goal and your progress. If you are stuck,
it gives a new clue about every 40 seconds. H hides it.

The missions come in this order.

1. The Weighing Gate. Three pressure plates are marked heavy (3 dots), medium (2 dots) and light (1 dot, up on a
   pillar). Put cubes and an alien egg on the plates to give each one the right weight. A plate glows cyan when
   it is right and flickers red when it is wrong. When all three are right, the gate opens. Reward: the power
   gear and an oxygen refill.
2. Fix the ship. Bring the power gear back and fit it in the socket on the ship's back wall. Reward: the ship's
   power and lights come back on.
3. The Lightwell. Put the power core in its cradle to start the light beam. Carry two mirrors to their pads and
   turn them with R so the beam bounces around the rock wall onto the receiver. With the flashlight off, glowing
   arrows on the ground show the beam's path. Reward: the blaster.

Not built yet:

Maze: find a map outside a maze and use it to get through.  Reward: a
ship part.

Boulder drop: drop a boulder onto a creature. The floor breaks and the creature falls in, stunned. Reward: a
ship part in the basement below.

call the puzzles by letters for future refernce


## 9. Progression and ending

Now: the goal of a run is to fit the power gear. The ship's lights come back on, and that is the end of the
current content.

Planned: a ship repair percentage made up of parts from each puzzle and smaller pieces around the map, collect and upgrade weapons to battle mosnters and an
escape sequence when it reaches 100%.


## 10. Interface

The HUD is an original design, loosely inspired by the general feel of No Man's Sky: see-through dark panels with
thin glowing outlines, bold capital headings and smooth fades. It doesn't copy that game's icons or layout. All
text uses the Rajdhani font (SIL Open Font License).

parameters display an oxygen ring with a countdown, plus health, stamina, the night vision battery and
the canister count.

Hotbar and inventory: 3 slots, a Tab screen with INVENTORY and MAP tabs, and short messages when you
pick something up.

Tutorial: teaches one control at a time: move, look, sprint, jump, flashlight, pick up, inventory and throw.
Each step clears when you do it, and Enter skips the whole tutorial.

Objective card and marker: the card shows for a few seconds when the objective changes, and a marker on screen
points to where to go next.

Tips: shown the first time you get a new item or reach the ladder.

Pause menu (Esc): Resume, Settings, Controls and Restart.

Settings: field of view (40 to 95 degrees, 65 by default), mouse sensitivity, graphics preset (Performance,
Balanced or High), an FPS counter and a button to replay the tutorial. All of them are saved between sessions.

The full controls are in README.md and on the pause menu's Controls page.

### Map

The MAP tab on the Tab screen replaced the old OBJECTIVES tab. Your current goal is still shown by the objective
card and the on-screen marker.

The map starts hidden under a metal foil cover. As you walk, the area around you is scratched away like a scratch
card, so the map only shows places you have been.

Walls block most of the reveal, so each zone only opens up once you walk into it.

The map shows the hub and the numbered maze zones. A white dot marks where you are, and the top right corner shows
how much of the map you have explored as a percentage.

What you have uncovered resets when you restart.

Changes: the objectives page is now this map. The objective is also separate from the tutorial: the tutorial ends
when the ship door opens, and the objective card and marker only appear once you are outside the ship. The
objective names the zone its puzzle is in, for example the Weighing Gate in Zone 1, so you can find it on the map.


## 11. Art and audio

Look: low-light sci-fi, mostly blue and purple outside, with warm amber on and inside the ship. Glowing
crystals and the creatures' glowing eyes help you find your way in the dark.

Sky: a stormy teal and purple night sky with stars, a broken ringed planet, lightning and shooting stars, drawn
by a shader made for the game.

Models: the ship hull, rocks and crystals were generated with Meshy AI (declared in the AI list). The puzzles,
creatures, gear and the ship interior are built from simple shapes and meshes made in code.

Audio: the grenade blast, the door's hiss and the flashlight click are made in code. The rest of the audio is
still to do (see section 13).




## 13. Open questions and next steps

1. Ending: what happens when the ship is fixed? A take-off scene, a repair percentage screen, or both?
2. Power source: where does the power source for the ship's middle column come from?
3. Electricity: keep it, so the booster and force gun have a cost, or cut it, because the oxygen timer already
   gives the run its pressure?
4. Unbuilt gear: build the booster, force gun and stun gun, or mark them as cut.
5. More puzzles: the target is 10-15 and 2 are built. The maze and the boulder drop are next.
6. Creature spawning: spawn points, and more creatures over time.
7. Audio: wind, footsteps, creature sounds and music.


## 14. AI use

The full list, with the prompts, is in Assets/AI_GENERATED_ASSETS.md.

3D models from Meshy AI: the ship hull, rocks and crystals.
