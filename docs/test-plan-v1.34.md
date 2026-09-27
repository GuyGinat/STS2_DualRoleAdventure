# v1.34 Test Plan

Playtest script for everything in `CHANGELOG.md` [Unreleased], plus the open reports that can be
checked in the same session. It is ordered so that one party and one save cover every step. It
takes about 30–40 minutes.

## 0. Setup (once)

- **Build:** the log must show `Revival v1.33+dev loaded (... marker=2026-09-21-dev)`. The dev DLL
  has been copied over both the `mods/DualRoleAdventure/` folder and the Workshop folder
  (`workshop/content/2868840/3772900244`). Steam puts the v1.33 Workshop copy back when it
  re-validates, so check the marker whenever something looks unfixed.
- **Log:** type `open logs` in the console. The file is `godot.log`. Mod lines start with
  `[LocalMultiControl]`.
- **Console:**
  - Open it with the backtick key. The full command set is enabled automatically because a mod is
    loaded.
  - Close the console before you press Tab: Tab also means "complete" inside the console.
  - Commands act on the character you control when you press Enter (`gold`, `potion`, `relic`,
    `draw`, `energy`, `card`, `godmode`, `block` with no index).
  - `win`, `kill`, `fight`, `room` and `travel` ignore which character you control.
- **Party:** Main menu → Multiplayer → Host → Local Multi-Control. Use **3 slots: Necrobinder,
  Necrobinder, Silent**. Duplicates are allowed; use +/- to add slots and Tab to move between
  them. Three characters are needed because cycling through them is what triggers the card bug.
- **Speed:** leave `instant` mode **OFF** for §1. The card bug depends on cards still animating
  when you switch, and instant mode removes that window. Turn it on (`instant`) for §2 onwards.

### Handy IDs

| What | ID |
|---|---|
| Easy fight | `SHRINKER_BEETLE_WEAK`, `NIBBITS_WEAK` |
| Silken Tress relic / Glam enchant | `SILKEN_TRESS` / `GLAM` |
| Selection potions | `DROPLET_OF_PRECOGNITION` (target's draw pile), `LIQUID_MEMORIES` (target's discard pile) |
| Osty summon cards | `BODYGUARD`, `SUMMON_FORTH` |
| Room types | `Monster`, `Elite`, `Boss`, `Treasure`, `Shop`, `Event`, `RestSite` |

`damage`, `block` and `power` take a creature index: allies first (players, then pets such as
Osty), then enemies. If the index is off by one, run `help damage` or experiment with small
amounts.

## 1. Cards disappearing after a switch (fix: hand rebuild)

1. From the map, run `fight SHRINKER_BEETLE_WEAK`.
2. Stock every character. Repeat this for each one: switch to them with Tab (console closed),
   then run `godmode`, `energy 30` and `draw 5`.
3. **Stress test:** play a card, and **while it is still flying or resolving**, press Tab.
   Repeat 15–20 times, cycling through all 3 characters. Mix in:
   - cards that exhaust or discard: `card <ID> Hand` for any exhaust card in that character's
     pool
   - a card played at an enemy that dies first, so the play is cancelled (`kill` right after
     releasing the card)
   - Tab pressed during a `draw 5`, while cards are still flying in
4. **Expected:**
   - Tab pressed mid-play is ignored briefly. The log shows
     `Switch ignored (...): cards still resolving (...)`. Pressing Tab again once the card lands
     works.
   - After every switch, the number of cards on screen equals that character's hand count. Check
     it against the top-right panel's card count, or open the draw pile to compare.
   - No card stays invisible or unclickable. Opening the draw pile is no longer needed to get
     cards back.
5. **Log check:** search for these. None of them should appear:
   - `刷新战斗UI失败` (combat UI refresh failed)
   - `控制上下文切换回滚` (control switch rolled back)
   - `already has a parent`
   - `Hand size 11`
   - `Cards-in-flight guard held over` (only acceptable if you deliberately held a card in
     targeting for 4 s or more)
   `Blocked a card node from another character` is fine: it means the draw-after-switch guard
   caught a stray card.
6. **Ghost hands:** press F8 and repeat a few switches. The overlay's cards must never be
   clickable in the main hand, and real hand cards must stay clickable.

## 2. Party status: Osty HP bars, party bars, active ring

Stay in the same fight, or start a new one with `fight NIBBITS_WEAK`, then `instant`.

1. Both Necrobinders should have an Osty at combat start (from their starting relic).
2. Control the Silent. **Expected:** both Ostys show HP bars without hovering, and so do both
   backgrounded Necrobinders.
3. Control Necrobinder 1. **Expected:** Necrobinder 2's Osty bar is visible. Necrobinder 1's
   own Osty behaves as in vanilla.
4. Change an Osty's HP: play `BODYGUARD` (`card BODYGUARD` first if it isn't in hand), or run
   `damage 3 <ostyIdx>`. **Expected:** the bar updates while backgrounded.
5. Kill an Osty with a large `damage` value. Its bar should go away and not come back.
6. The golden ring sits under the controlled character and follows each Tab.

## 3. Restart Room / Continue on the rewards screen (fix: black screen)

Keep `instant` on. Use a **real map combat node** at least once, because `fight` and `room`
write a synthetic map entry. Run `travel` to walk to any combat node on the map.

1. Enter a combat, run `win`, and you land on the rewards screen.
   **Pause → Restart Room.** Expected: the room reloads onto the rewards screen and the screen is
   not black. Log: `ESC 快速重启已直接完成读档并进入游戏。` (quick restart finished loading).
2. Same as step 1, but first open a **card reward** (the pick-1-of-3 screen), then Restart Room.
3. Same as step 1, but **Save & Quit**, then **Continue** from the main menu.
4. After each reload, finish the rewards and continue to the next room: the run must progress
   normally.
5. **Gold animation:** control character 1 and run `gold 300`, then switch characters a few times and
   run `gold 300` again. The top-bar counter should tick up each time, not jump. Buy something at a
   shop and check that it ticks down too.
6. **Mirroring still works after a restart:** control character 2 and run `gold 50`. Every
   character's gold should rise, including in the top-right panels. Do the same with
   `potion <any ID>` and `relic <any ID>`. Before this fix a stuck reward flag could silently
   turn this copying off.
7. **Rewards per character are still separate:** on a rewards screen, each character's rewards
   carry their own label, and claiming gold for one does not copy it to the others.

## 4. Silken Tress (Glam on the first reward)

1. Control character 1 and run `relic SILKEN_TRESS`. This takes away all of their gold, so do it
   before any gold test.
2. Run `fight SHRINKER_BEETLE_WEAK`, then `win`.
3. **Expected:** character 1's card reward shows Glam-enchanted cards. The other characters'
   card rewards do not.

## 5. Shop: slot-2 potion purchase

1. Tab to character 2 and run `gold 300`, then `room Shop`.
2. Buy a potion as character 2. **Expected:** character 2's gold goes down, and the potion
   lands in character 2's belt. The potion bar shows character 2's belt.
3. Tab to character 1. The bar should switch to character 1's belt.

## 6. Cross-character selection potions (open report B)

1. Enter a fight. As character 2, run `potion DROPLET_OF_PRECOGNITION`.
2. Use it on **character 1**, not yourself.
3. **Expected:** a card-select screen for character 1's draw pile appears and the chosen card
   goes to character 1's hand. Tab to character 1 to see it.
4. Repeat with `LIQUID_MEMORIES`.
5. If nothing happens, search the log for `药水动作等待选择超过2000ms` (potion action waited for
   a selection over 2000 ms) and keep the log. That is the evidence report B still needs.

## 7. Rest site (open report A)

1. Run `room RestSite`. Rest with one character and Smith with another.
2. Leave to the map and enter the next room.
3. **Expected:** no black screen. If it happens, keep the log: report A still has none.

## After the session

- Keep `godot.log` if anything failed. Run `getlogs v134-test` in the console to zip the logs.
- Everything passing means these can be ticked in `TODO.md` ("Resolved by re-audit" section
  and items A/B), and the build is ready for the v1.34 release flow (`AGENTS.md` §7).
