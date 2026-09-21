# Dev-Console Commands (for mod testing)

Useful commands for jumping around the run flow while reproducing and verifying fixes. Sourced from the game's `Core/DevConsole/ConsoleCommands/` implementations (see decompiled `src/`).

## Most-used

| Command | Effect |
|---|---|
| `event THE_LEGENDS_WERE_TRUE` | trigger the treasure-map event |
| `event CRYSTAL_SPHERE` | trigger the Crystal Sphere divination event |
| `act 2` | jump straight to act 2 |
| `room Event` / `room Treasure` / `room RestSite` / `room Shop` / `room Monster` | jump to a room of that type (a `RoomType` name: `Monster`, `Elite`, `Boss`, `Treasure`, `Shop`, `Event`, `RestSite`) |
| `travel` | toggle free travel on the map (jump to any node) |

| `fight SHRINKER_BEETLE_WEAK` | jump into a specific (easy) encounter |
| `win` / `kill [all\|idx]` | win the combat / kill enemies |
| `draw <n>` / `energy <n>` / `godmode` / `block <n> [idx]` | combat helpers for the **controlled** character |
| `card <ID> [Hand\|Draw\|Discard\|Exhaust\|Deck]` / `gold <n>` / `potion <ID>` / `relic <ID>` | give the **controlled** character a card / gold / potion / relic |
| `damage <n> [idx]` / `heal <n> [allyIdx]` | damage all enemies, or a creature by index (allies incl. pets first, then enemies) |
| `instant` | instant animations (don't use it when testing timing-sensitive switch bugs) |
| `open logs` / `getlogs <name>` | open the log folder / zip the logs |

## Notes

- The full command set is enabled whenever a mod is loaded (`ModManager.IsRunningModded()`); open the console with the backtick key. Close it before pressing Tab to switch characters (Tab is console autocomplete).
- Player-scoped commands act on the character you **currently control** (the mod switches `LocalContext`); in combat they queue as that character's play-phase action.

- `event <ID>` takes the uppercase-underscore event ID (e.g. `WELCOME_TO_WONGOS`), not a display name.
- `act <n>` is the fastest regression-test entry point.
- A full ID reference table (all `card` and `event` codes, extracted from `Core/Models`) is archived in Chinese at `docs/archive/console-id-reference.zh.md`; the IDs themselves are English and can be used directly.

See `docs/test-plan-v1.34.md` for a full release playtest built on these commands.

## Typical mod-test sequence

1. `act 2`
2. `event THE_LEGENDS_WERE_TRUE` (acquire the treasure map)
3. Proceed to a treasure node and verify per-character settlement (each character loses the map and gains the gold).
