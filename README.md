# Handwork

Configurable interaction timing for Vintage Story (knapping, clay forming, smithing, panning, chiseling, hoe, scythe), with hold-to-auto for knapping, clay forming, and anvil smithing.

## Requirements

- Vintage Story 1.23.0-pre.4 (nightly build)
- Install on both client and server (works in singleplayer and multiplayer).

## Installation

Place the `Handwork-0.3.0-pre.4.zip` file in your `Mods` folder on the client and server.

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

## Ignition timing

`Ignition.TimeScale` (default `1.0`, range 0.1-10) multiplies every ignition time: effective time = individual milliseconds * TimeScale, clamped to 0.1-5000 ms (0.5 = twice as fast, 2.0 = twice as slow). `Ignition.FirestarterRollChance` (default `0.25`, range 0.1-1.0) is the chance that a firestarter attempt succeeds per stop; `1.0` always ignites on the first attempt. `Ignition.TorchActionMilliseconds` (default `3200`) is the lit-torch ignition/generic fire placement hold time. The individual `Firestarter*Milliseconds` and `LightTorchFrom*Milliseconds` values default to vanilla timings; use the config screen, `ModConfig/handwork.json`, or `/handwork config get ignition` / `/handwork config set ignition <key> <value>`.
## Commands

```
/handwork config list
/handwork config get <system>
/handwork config set <system> <key> <value>
/handwork config reload
```

Example: `/handwork config set chiseling interval 100`
