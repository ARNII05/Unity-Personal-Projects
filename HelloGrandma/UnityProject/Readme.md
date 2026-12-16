# Hello, Grandma!

**Hello, Grandma!** is a 2D online cooperative adventure for two players, developed with Unity and C#. Explore a procedurally generated world, gather resources, craft useful items and work together to complete Grandma's request while dealing with dangerous creatures.

The project focuses on cooperative gameplay, procedural map generation, networked systems and enemy AI.

## Screenshots

### Main Menu

![Main Menu](../screenshots/MainMenu.png)

### Choose Your Role

![Role Selection](../screenshots/RolSelector.png)

### Cooperative Gameplay

![Cooperative Gameplay](../screenshots/NormalGameplay.png)

### World Map

![World Map](../screenshots/Map.png)

## Gameplay

Each match takes place on a procedurally generated **7 × 7 map** made up of interconnected zones. Players choose complementary roles and explore the world, collecting resources and overcoming obstacles together.

The main objective is to deliver **two bouquets to Grandma**. Each bouquet requires **20 flowers**, so both players need to coordinate their exploration and resource gathering.

### Playable roles

- **Gardener:** Collects flowers and crafts bouquets. Starts with the Bestiary, which provides information about the enemy.
- **Builder:** Collects branches and crafts logs, which are used to build bridges across rivers.

Both roles have different responsibilities and crafting recipes, encouraging players to cooperate.

## Enemies

At the start of a match, players can configure which enemy will appear. They can choose a specific enemy or let the game select one.

### Wolf

The wolf explores the map, detects and chases players, and can steal items from their inventories. After catching a player, it takes stolen resources back to its den.

Players can use meat to distract the wolf, while the Bestiary and other tools help them understand and track its behaviour.

![Wolf](../screenshots/Wolf.png)

### Owl

The owl creates a curse that affects parts of the map by blocking connections between zones. The cursed area can expand, changing the routes available to players as the match progresses.

Players can use runic keys to break cursed barriers. The Builder can also craft a purification amulet by collecting purification fragments, giving the team another way to deal with the curse.

![Owl Curse](../screenshots/OwlCurse.gif)

## Bestiary

The Bestiary provides information about the creatures players may encounter during a match.

| Wolf | Owl |
| --- | --- |
| ![Wolf Bestiary](../screenshots/BestiaryWolf.png) | ![Owl Bestiary](../screenshots/BestiaryOwl.png) |

## Inventory and Match Results

Players manage their resources and items through an inventory system, and can review the outcome of a match on the end-game screen.

| Inventory | Match Results |
| --- | --- |
| ![Inventory](../screenshots/Inventory_.png) | ![Match Results](../screenshots/EndGamePanel.png) |

## World and gameplay systems

- **Procedural map generation:** A 7 × 7 grid of zones, generated with configurable seeds.
- **Exploration:** Different zone types, including camps, rivers, swamps, ruins, villages, fields and other locations.
- **Resource gathering:** Collect flowers, branches, meat, coins and special items.
- **Crafting:** Convert flowers into bouquets and branches into logs.
- **Bridges:** Use crafted logs to cross rivers and reach otherwise inaccessible areas.
- **Inventory and storage:** Manage individual inventories, interact with chests and transfer items.
- **Village trading:** Buy and sell items using coins.
- **Ancient chests:** Find Ancient Relics and use them to unlock special chests. Each chest requires **one Ancient Relic**.
- **Special items and buffs:** Discover items such as the Map, Bestiary, Agility Potion, Luck Potion and Ancestral Necklace.
- **Cooperative objective:** Work together to deliver the required bouquets to Grandma.

## Online multiplayer

Hello, Grandma! is designed for **two-player online co-op**.

- One player hosts a session and the other joins using a join code.
- Unity Relay provides connectivity between players.
- Netcode for GameObjects synchronizes the multiplayer session.
- Important gameplay operations are server-authoritative, including inventory changes and item transactions.
- Player roles, positions, interactions and shared game state are synchronized across the session.

## User interface and features

The project includes a main menu, online lobby, role selection, player names, inventory and chest interfaces, crafting and trading menus, an in-game map, Bestiary, buffs interface and match-end screens.

It also includes audio settings and ambient presentation elements in the menu.

## Procedural generation and replayability

Matches can be generated using a configurable seed, allowing the same map layout to be reproduced for testing or shared challenges. The enemy can also be selected through the game configuration, making it possible to test different combinations of maps and enemy behaviour.

## Technology

| Technology | Use |
| --- | --- |
| Unity 6.3 | Game engine |
| C# | Gameplay and systems programming |
| Universal Render Pipeline (URP) | Rendering |
| Netcode for GameObjects | Multiplayer networking |
| Unity Transport | Network transport |
| Unity Relay | Online connectivity |
| Unity Authentication | Player authentication |
| Input System | Input handling |
| TextMesh Pro | UI text |
| Git / GitHub | Version control |

## Development status

Hello, Grandma! is an ongoing personal project. Its main gameplay systems and two-player online structure are implemented, and development continues with gameplay testing, balancing, bug fixing and presentation improvements.

## Project structure

This repository contains the Unity project, including its scenes, scripts, prefabs, assets, packages and project settings.

The main gameplay code is organized under `Assets/MyProject/Scripts/ZoneGame`.

## About

Hello, Grandma! is a personal game development project created to explore the challenges of building a cooperative multiplayer game, including network synchronization, procedural generation, enemy behaviour, resource management and interconnected gameplay systems.
