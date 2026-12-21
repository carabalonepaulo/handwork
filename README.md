# Handwork

Configurable interaction timing for Vintage Story (knapping, clay forming, smithing, panning, chiseling, hoe, scythe), with hold-to-auto for knapping, clay forming, and anvil smithing.

## Requirements

- Vintage Story 1.23.0-pre.4 (nightly build)
- Install on both client and server (works in singleplayer and multiplayer).

## Installation

Place the `Handwork-0.2.3-pre.4.zip` file in your `Mods` folder on the client and server.

## Configuration

Edit `ModConfig/handwork.json`, use the in-game config screen (with ConfigKit or ConfigLib), or use `/handwork config` commands (requires admin).

| System | Settings | Default |
| --- | --- | --- |
| Knapping | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 250, 250, false |
| ClayForming | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 250, 250, false |
| Smithing | `ManualIntervalMilliseconds`, `AutoIntervalMilliseconds`, `AutoEnabled` | 750, 750, false |
| Panning | `IntervalMilliseconds` | 4000 |
| Chiseling | `IntervalMilliseconds` | 250 |
| Hoe | `IntervalMilliseconds` | 1000 |
| Scythe | `IntervalMilliseconds`, `StopOnRelease` | 1733, false |

All intervals are in milliseconds (0.1-5000; Scythe minimum 150). Panning, chiseling, hoe and scythe are manual only. `Scythe.StopOnRelease` (default `false`) stops the scythe swing immediately when left click is released instead of finishing the swing animation (non-vanilla; vanilla finishes the swing).

## Auto mode

Auto mode is disabled by default (`AutoEnabled: false`); enable it per system in the config. Hold `R` (rebindable) while looking at a knapping surface, clay formation, or anvil to automatically complete the current recipe. For anvil recipes that require additional metal, keep heated ingots of the matching metal in your hotbar.

## Commands

```
/handwork config list
/handwork config get <system>
/handwork config set <system> <key> <value>
/handwork config reload
```

Example: `/handwork config set chiseling interval 100`
