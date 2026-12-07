# Gamedevproject

A first-person survival game on a dark alien planet. You wake up next to your broken ship with a limited supply of oxygen, a monster wandering nearby and a night that keeps getting darker. Solve the puzzles, find the ship's missing power gear and bring it back to get the lights on.

**Play in the browser:** https://fastct01.github.io/Gamedevproject/

Click on the game once it has loaded so it can take the mouse. Press Esc at any time to pause.

## Controls

| Key | Action |
| --- | --- |
| W A S D | Move |
| Mouse | Look around |
| Shift | Sprint (uses stamina, and oxygen runs out faster) |
| Space | Jump |
| F | Flashlight on / off |
| Right click or E | Pick up / drop an object, pick up items |
| Hold right click | Push or pull something too heavy to lift |
| Left click | Throw the object you're holding, fire the blaster, throw a grenade |
| R | Turn a mirror 45° (the one you hold or the one you look at) |
| 1 2 3 | Equip a hotbar slot, or use the item in it |
| Tab | Open the inventory (drag items between slots) |
| Esc | Pause menu: Resume or Restart |

## How to play

### Stay alive

- **Oxygen** (blue bar, right side). A full tank lasts about 3 minutes outside and drains faster while you sprint. Stand inside a blue circle, like the one at the ship, to refill it. If it runs out the game is over.
- **Health** (red bar, right side). The monster hurts you when it touches you, and so do long falls. You heal inside the ship.
- **Stamina** (white line under the hotbar). Sprinting uses it up, and it comes back when you stop sprinting.
- If you die or run out of oxygen, press **R** to start again. You can also restart from the pause menu.

### The monster

The red creature guards its own area and never leaves it. It only chases you while you are inside its area **with your flashlight on**. Switch the light off and it loses track of you after a few seconds. It is faster than walking but slower than sprinting.

You can fight back. Each blaster shot hurts it and makes it stagger, and four hits finish it off. A grenade that goes off close to it kills it in one go.

### Puzzles

**The Weighing Gate.** A walled area with oxygen tanks behind a gate. In front of it are three pressure plates marked with dots: heavy (3 dots), medium (2 dots) and light (1 dot, up on a pillar). Use the cubes and the alien egg lying around to put the right weight on each plate. A plate glows cyan when the weight is right and flickers red when it's wrong. When all three are right the gate opens, giving you an oxygen refill and the **blaster**.

**The Lightwell.** Find the power core and put it in the cradle next to the light emitter to switch on its beam. Carry the two mirrors onto their pads and turn them with **R** so the beam bounces around the rock wall and hits the receiver. Stuck? Turn your flashlight off: glowing arrows on the ground show where the beam should go. When the receiver lights up the well opens, and the **power gear** is inside.

**Fix the ship.** Bring the power gear back to the ship and right-click the socket on the wall. The ship's lights come back on.

### Items

- **Hotbar.** Your hotbar has 3 slots, and they start locked. Picking up items unlocks them. The power gear doesn't go in the hotbar: you'll find it under Collectables when you press Tab.
- **Oxygen boost.** Waiting on top of one of the parkour platforms. Press its slot number to use it: it fills your oxygen and stops it draining for 2 minutes.
- **Grenades.** Found in a crate in the parkour area. You can carry up to 5. Equip them from the hotbar and left-click to throw. Once you've thrown the last one, you have to find more.

## Running the project

1. Install **Unity 6000.3.26f1** (Unity 6.3) with Unity Hub.
2. Open this folder as a project.
3. Open `Assets/Scenes/SampleScene.unity` and press Play.

To make a web build, use **Tools > Build > WebGL for GitHub Pages** in the Unity menu. The build ends up in `Builds/WebGL`, ready to upload to the `gh-pages` branch.
