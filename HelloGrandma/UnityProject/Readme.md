# Hello, Grandma! — Online Co-op Adventure

**Hello, Grandma!** is a 2D online cooperative exploration and survival game developed with **Unity and C#** for two players. Explore a procedurally generated forest, gather resources, craft items and work together to deliver two bouquets of flowers to Grandma while avoiding a dangerous wolf.

> **Development status:** Playable alpha. Core gameplay and online multiplayer systems are implemented, with ongoing testing, balancing and polish.

## Gameplay

Each match takes place in a randomly generated **7 × 7 grid of 49 interconnected zones**. Players share the same world but can explore independently, manage their own inventories and cooperate using complementary abilities.

- **Gardener:** Crafts bouquets from flowers and starts with a Radar to track the wolf.
- **Builder:** Crafts logs from branches to build bridges across rivers and starts with a Map to explore surrounding zones.

To win, players must deliver **two bouquets (20 flowers each)** to Grandma's House. They can also collect Ancient Relics, unlock the special chest in the Ruins, trade with the Village and recover stolen resources from the wolf's den.

## Features

### Online multiplayer

- Two-player online co-op using Unity Relay and Netcode for GameObjects.
- Host and join sessions using a join code.
- Role selection lobby, player names and connection latency display.
- Shared world state with server-authoritative gameplay operations.
- Synchronized inventories, item interactions, crafting, trading and match progression.
- Network-aware scene transitions, disconnection handling and return to the main menu.

### World and gameplay systems

- **Procedural generation:** Randomized map layouts, resource distribution and special-zone placement constraints.
- **Zone-based exploration:** Independent player movement, rivers, bridges, swamps, ruins, villages and other interactive locations.
- **Inventory and storage:** Limited inventory capacity, shared chests, item transfers and validation of quantities and available space.
- **Role-specific crafting:** Complementary recipes for bouquets and logs.
- **Village economy:** Buy and sell items with coins, shared shop stock and transaction validation.
- **Ancient Relics:** Collect three relics to unlock a special chest containing unique rewards.
- **Buffs and special items:** Agility Potion, Luck Potion and Ancestral Necklace provide movement or survival advantages.
- **Resource recovery:** Periodic checks replenish essential resources when necessary to help prevent unwinnable matches.
- **Victory system:** Shared objective tracking and end-of-match flow.

### Wolf AI

The wolf navigates the generated world using BFS pathfinding and a priority-based behaviour system:

1. Return to its den to store stolen items.
2. Pursue meat used as a distraction.
3. Detect and chase nearby players.
4. Roam the forest when no higher-priority target is available.

When the wolf catches a player, it can steal resources and carry them back to its den. Players can use meat to distract it, special items to protect themselves and the Radar to track its behaviour.

### User interface and presentation

- Main menu with a layered forest parallax background and ambient audio.
- Online session creation and joining interface.
- Player name customization and cooperative role selection.
- Inventory, chest, crafting and trading interfaces with contextual feedback.
- Item tooltips and descriptions.
- Map coordinates and Radar information, including the wolf's current behaviour.
- End-of-match and disconnection messages.

## Technical overview

The game uses a **host-client architecture**, with Unity Relay providing online connectivity. Important shared gameplay operations are handled by the server, including trading and inventory-related validation.

The project brings together procedural generation, grid-based pathfinding, enemy AI, resource management and networked gameplay systems within a single cooperative experience.

| Technology | Purpose |
| --- | --- |
| Unity 6.3 | Game engine |
| C# | Gameplay and system development |
| Universal Render Pipeline (URP) | 2D rendering |
| Netcode for GameObjects | Multiplayer synchronization and RPCs |
| Unity Transport | Network communication |
| Unity Relay | Online connectivity through join codes |
| Unity Authentication | Player authentication for online services |
| Input System | Player input |
| UGUI and TextMeshPro | User interface |
| BFS | Grid-based pathfinding |
| Git and GitHub | Version control |

## How to play

1. One player creates an online session from the main menu.
2. Share the generated join code with the second player.
3. Join the session and select complementary roles.
4. Explore the forest, gather resources and cooperate to overcome obstacles.
5. Deliver two bouquets to Grandma to complete the match.

## Project status

The core gameplay loop is playable, from creating an online session to completing the cooperative objective. Ongoing development focuses on multiplayer testing, gameplay balance, UI refinement and overall polish.

## Project structure

The Unity project is located in [`ConcursilloV3/ZoneGame`](https://github.com/ARNII05/Unity-Personal-Projects/tree/main/ConcursilloV3/ZoneGame).

Gameplay scripts, scenes, prefabs, assets and project settings are organized within the Unity project.

## About the project

Hello, Grandma! is a personal game development project focused on building a complete cooperative multiplayer experience and gaining practical experience with C#, software architecture, network synchronization, procedural generation, AI and interconnected gameplay systems.
