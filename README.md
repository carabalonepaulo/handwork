# Handwork

Configurable interaction timing for Vintage Story (knapping, clay forming, smithing, panning, chiseling, hoe, scythe), with hold-to-auto for knapping, clay forming, and anvil smithing.

## Requirements

- Vintage Story 1.23.0-pre.4 (nightly build)
- Install on both client and server (works in singleplayer and multiplayer).

## Installation

Place the `Handwork-0.1.10-pre.4.zip` file in your `Mods` folder on the client and server.

## Configuration

Edit `ModConfig/handwork.json`, use the in-game config screen (with ConfigKit or ConfigLib), or use `/handwork config` commands (requires admin).

| System | Settings | Default |
| --- | --- | --- |
| Knapping | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 100, 200, true |
| ClayForming | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 100, 175, true |
| Smithing | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 200, 250, true |
| Panning | `IntervalMilliseconds` | 1750 |
| Chiseling | `IntervalMilliseconds` | 200 |
| Hoe | `IntervalMilliseconds` | 500 |
| Scythe | `IntervalMilliseconds` | 800 |

All intervals are in milliseconds (0.1-5000; Scythe minimum 150). Panning, chiseling, hoe and scythe are manual only.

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
