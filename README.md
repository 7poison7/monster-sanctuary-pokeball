# Monster Sanctuary Pokeball

A Monster Sanctuary mod (BepInEx 5) that adds a new way to get monsters: weaken an enemy and throw a Poke Ball at it. If the capture succeeds, it joins your reserve with its level and skills, and the battle goes on against the rest of the group. You still get the gold, experience, items and Egg.

In-game text is available in English and Portuguese.

## Features

| Ball | Multiplier | Keeper Stronghold shop rank | Price |
|---|---|---|---|
| Poke Ball | x1 | Aspirant | 50 |
| Great Ball | x1.5 | Keeper Seeker | 150 |
| Premier Ball | x1.75 | Keeper Ranger | 300 |
| Ultra Ball | x2 | Keeper Champion | 600 |
| Master Ball | guaranteed capture | Keeper Master | 5000 |

- Balls can also drop from Reward Boxes.
- Capture chance depends on the target's health, rarity, buffs, debuffs, stacks and shield. Champions are harder to catch, and unique champions even more so.
- Works against wild monsters and champions. It is disabled against Keepers, online, in the Infinity Arena, in champion rematches and in NPC battles.
- The Monster Bell also brings back the defeated champions in the room. These rematches don't change your stars, score or rank, but they do give the rewards again.

## Installing and building

Requires BepInEx 5.4.23 (x64). The sprite sheet is not included in this repository: to build, add your own as `assets/pokeballs_transparente.png` and adjust the game paths in `plugin/MSPokeball.csproj`. Back up your save before using the mod.

Fan project, not affiliated with the owners of Monster Sanctuary or Pokémon.
