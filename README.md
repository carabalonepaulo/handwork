# Handwork

Configurable interaction timing for Vintage Story, with optional hold-to-auto for knapping, clay forming, and anvil smithing.

## Requirements

- Vintage Story 1.22.x
- Install on both client and server (works in singleplayer and multiplayer).

## Installation

Place the `Handwork-0.1.2.zip` file in your `Mods` folder on the client and server.

## Configuration

Edit `ModConfig/handwork.json`, use the in-game config screen (with ConfigKit or ConfigLib), or use `/handwork config` commands (requires admin).

| System | Settings | Default |
| --- | --- | --- |
| Knapping | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 25, 25, false |
| ClayForming | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 25, 25, false |
| Smithing | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 75, 75, false |
| Panning | `IntervalMilliseconds` | 4000 |
| Chiseling | `IntervalMilliseconds` | 250 |

All intervals are in milliseconds (0.1Ã¢â‚¬â€œ5000). Panning and chiseling are manual only.

## Auto mode

Hold `R` (rebindable) while looking at a knapping surface, clay formation, or anvil to automatically complete the current recipe. For anvil recipes that require additional metal, keep heated ingots of the matching metal in your hotbar.

## Commands

```
/handwork config list
/handwork config get <system>
/handwork config set <system> <key> <value>
/handwork config reload
```

Example: `/handwork config set chiseling interval 100`


