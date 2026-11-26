# Changelog

Notable versions and key changes of `LocalMultiControl` / `DualRoleAdventure`. Entries up to v1.30 are translated from the original author's Chinese changelog; the fuller day-by-day history lives in `docs/archive/player-update-history.zh.md`.

## [Unreleased]

## [v1.34] - 2026-11-26

### Added
- Always-visible HP/block bars for backgrounded characters in combat (previously their state display only appeared while hovered, so their block was usually invisible). Settings key `alwaysShowPartyStatus`, default on.
- Backgrounded characters' pets (each Necrobinder's Osty) keep their HP bars visible too, so every Osty's HP is readable without hovering (Workshop request, 2026-09-06). Same `alwaysShowPartyStatus` key.
- A soft golden ring under the currently controlled character marks who is active. Settings key `showActiveCharacterMarker`, default on. (The game's white hover rim lives in the Spine scene shader and isn't reachable from C#, so the ring is the equivalent.)

### Changed
- The character-switch arrows (next to the End Turn button and on the teammate panels) are now hidden by default — Tab/Shift+Tab and right-clicking a teammate panel still switch. Settings key `showSwitchArrows`, default off, brings them back.

### Fixed
- Adapted to game v0.114.0 (2026-11-25; adds Blitz and Dread modes). Compile-level API breaks since v0.111.0:
  - `GameMode.Custom` was removed; custom runs are now `StartHost(gameMode, isCustom: true)`. The Local Multi-Control custom-run hook keys on `isCustom`.
  - `StartRunLobbyPlayer.maxMultiplayerAscensionUnlocked` split into `maxStandardAscension` / `maxBlitzAscension`, and `AddLocalHostPlayerInternal` takes both. Local characters get the full standard (10) and Blitz (5) tracks; the lobby's max ascension follows the selected mode.
  - `IStartRunLobbyListener.PlayerChanged` dropped `isRandomCharacterResolution`; `ICharacterSelectButtonDelegate.SelectCharacter` dropped its `CharacterModel` argument.
  - `INetHostGameService.DisconnectClient` gained a `debugReason` parameter.
  - `RelicPickingResult.relicIndex` is now required (5+ character treasure fast path).
  - The static card-selector stack moved to `RunManager.CardSelectorStack`, one stack per player. The Wakuu autoplay selector is pushed for its own player, and the stale-selector check scans every player's stack.
  - Shops: the game now keeps one inventory per player in `RunManager.MerchantSynchronizer` and resolves purchases for the local-context player. The mod's own per-character inventory builder is gone; the shop UI just shows the controlled character's vanilla inventory (Blitz shops included, though the Blitz shop screen isn't rebuilt on a switch).
  - The Host menu's mode cards moved into `%ButtonContainer` (scene-unique names), so the Local Multi-Control card was never injected ("StandardButton not found"). Cards are now found by unique name; the container lays out the extra card, and its portrait is set explicitly.
  - `OneOffSynchronizer.DoLocalMerchantCardRemoval` was removed (card removal is per player now); its ownership log patch is dropped.
- Runtime (string-reflection) breaks: `TreasureRoomRelicSynchronizer._playerCollection` became `_runState` (read with a fallback). `CreatureCmd.Kill` gained a `cardSource` overload that every other overload funnels into, so the immediate win check now patches that overload (the old target would have missed kills from callers that pass a card).
- Gambling Chip, Toasty Mittens and other start-of-turn hand selections only worked for the character being controlled (Workshop report, 2026-11-02). The prompt opens on the shared hand, which shows only the controlled character's cards. The switch to the choosing character was deferred a frame and refused outside the play phase, so at turn start the prompt opened on the wrong hand. On game v0.114 a second cause appeared: a turn-start choice for a background character was treated as belonging to a remote player, so it was never queued and that character's turn start silently stopped (no prompt, no Strength from Toasty Mittens). Turn-start choices for any local character are now queued as local, and control switches to the choosing character just before their hand selection opens, waiting until any other character's open selection is finished.
- Cards disappearing from the hand after switching characters in combat (Workshop report, 2026-09-06; present since the original author's hand rebuild, v1.33 included). The switch rebuilt the hand without returning the old card nodes to the game's node pool and created a second node for any card still resolving (a played card stays in the Hand pile until its action executes). The duplicates confused the game's by-card lookups, and pooled nodes still owned by fade-out animations were recycled into the hand and faded away. Opening a pile screen "fixed" it by flushing the pool. Now switching waits until played cards have finished resolving (a 4 s fail-safe for repeated presses stops it getting stuck), the rebuild never double-creates a card and recycles the old nodes, a card that finishes drawing after a switch can no longer land in the wrong character's hand, and a failed rebuild rolls back completely instead of leaving the pile buttons on the new character.
- Black screen after Restart Room (or Save & Quit → Continue) on the post-combat rewards or card-reward screen (Workshop report, 2026-09-03; regression in v1.33). Loading a won combat room re-offers its rewards, and the merged reward offer waited for the player to finish the rewards screen, so the load never returned and never faded back in. The offer no longer waits, as in vanilla. Also: a failed quick restart now returns to the main menu with an error popup instead of staying black, and the reward-merge state is reset on run cleanup (a stale flag could silently disable gold/potion/relic mirroring for the rest of the session).
- The gold counter stopped animating its count-down after switching characters (and the HP readout had the same stacking problem). Re-binding the top bar on a switch called vanilla's Initialize, which only subscribes, so handlers piled up; a mirrored gold change then fired the label several times and a zero-delta call ended the running animation. Stale handlers are detached before re-binding.
- Ghost hands showed wrong card names/descriptions (e.g. a "Strike+" title over Noxious Fumes art) and "Broken Card / If you can read this, there is a bug" placeholders. The overlay never called `NCard.UpdateVisuals`, which writes the title, description and cost (assigning the model only reloads the art), so recycled nodes kept the previous card's text and fresh nodes showed the scene placeholder. This was the real cause of the long-standing ghost-hands "Broken Card" reports; the hand itself was never broken.
- Backgrounded characters' HP bars only appeared after hovering them, and bars flickered on hover. Vanilla hides remote bars by zeroing their alpha while leaving them "visible", which the party-status refresh missed; the vanilla hover fade-out/fade-in is now also skipped for living player and pet bars while party status is on.
- Ghost hands card nodes restore their mouse/focus settings before returning to the node pool, so a recycled node can't reach the real hand unclickable.
- Ghost hands no longer renders "Broken Card" placeholders (`DeprecatedCard`) from a backgrounded character's hand; when placeholders are present, a diagnostic is logged (they indicate the hand itself holds unresolved cards — root cause still under investigation, plus a play-queue diagnostic that logs the exact unresolved combat-card index).
- Ghost hands card nodes now clear their model before returning to the game's node pool, preventing stale visuals on recycled cards and a model-subscription leak.

### Notes
- Playtested in-game on v0.114.0 (2026-11-26): Host menu entry, combat switching, Gambling Chip / Toasty Mittens on a background character, rewards, shop (per-character stock), treasure, cross-character selection potions (Droplet of Precognition, Liquid Memories) and rest site.
- Not yet tested: Blitz mode with several local characters (the Local Multi-Control entry starts Custom runs).

## [v1.33] - 2026-09-01

### Added
- Optional extra cross-character card group (original author's unfinished v1.30 design): with `"extraCrossCharacterCardReward": true` in `user://dual_role_adventure_settings.json`, each character's post-combat rewards include one extra pick-1-of-3 group drawn from the other characters' card pools. Off by default.

### Fixed
- Ghost hands: Ctrl+Arrow repositioning is now polled from raw key state per frame — arrow-key events could be consumed by other UI before reaching the mod (Ctrl+Right did nothing; Workshop report, 2026-08-26). The overlay offset is also clamped to the visible screen on every nudge and on config load, so a position saved off-screen heals itself.
- Ghost hands settings saves no longer erase settings keys owned by other features (the file is now merged, not rewritten).
- Silken Tress (and any other one-shot, generation-time reward modifier) losing its effect in multi-character runs (Workshop report, 2026-07-28). Vanilla `CombatRoom.OfferRoomEndRewards` generates every player's `RewardsSet` — running the card-reward modify hooks and burning Silken Tress's one-shot `IsUsed` — before calling `Offer`; the mod's merge patch on `Offer` then discarded those sets and regenerated, so the Glam-enchanted cards existed only on the invisible first pass. The merge point moved up to `CombatRoom.OfferRoomEndRewards` itself (`CombatRoomOfferRewardsPatch`): each set is generated exactly once, the reward RNG no longer advances twice, and `Hook.BeforeCombatRewardOffered` now fires on the sets that are actually displayed (previously it only ran on the discarded ones). The `Offer`/`OfferForRoomEnd` merge patches remain as deduped backstops.

## [v1.32] - 2026-08-23

Compatibility release. The mod stopped loading after the game's v0.110.0 / v0.111.0 patches
(reported on the Workshop page by several players).

### Fixed
- Adapted to game v0.111.0 (2026-08-13). Compile-level API breaks since v0.109.0:
  - `LobbyPlayer` was renamed `StartRunLobbyPlayer` (same layout; the 16-player slot-id bit-width transpilers now target it).
  - `INetGameService` gained `LocalVersion`; `INetHostGameService` gained `ClientConnectionFailed` and `GetVersionInfoForPeer`. The loopback service reports `PeerVersionInfo.LocalDefault()` for every peer — the game dereferences `GetVersionInfoForPeer(...).Value` unguarded in all three lobbies, so it must never be null.
  - `ILoadRunLobbyListener.PlayerConnected` now takes a `LoadRunLobbyPlayer` instead of a `ulong`.
  - `LoadRunLobby` dropped `ConnectedPlayerIds` and the private `_readyPlayers` set; membership and readiness both live in the public `Players` list of `LoadRunLobbyPlayer` structs. The load-save auto-ready patch now adds/readies the other local characters in that list (previously it reflected on `_readyPlayers`, which would have silently done nothing).
  - `StartRunLobby.MaxPlayers` became the private readonly field `_maxPlayers`; the 12-character capacity raise now targets that field.
  - `NControllerManager.IsUsingController` was removed; controller-hint checks use `InputType == InputType.Controller`.
- Runtime (string-reflection) break: `CombatManager._playersReadyToBeginEnemyTurn` no longer exists. Combat ready sets moved into an internal `CombatTurnState` (`_turnState`) guarded by `ReadyLock`, and the player→enemy transition is now a `BeginEnemyTurnSignalSource` task awaited by the turn loop. The enemy-turn auto-ready patch now mirrors readiness into `turnState.PlayersReadyToBeginEnemyTurn` under the lock, and its fallback completes the signal (idempotent) instead of invoking `AfterAllPlayersReadyToBeginEnemyTurn` directly, which would now run the transition twice.

### Notes
- Static sweep of all string-based Harmony/reflection targets against decompiled v0.111.0: 163 resolve. Remaining misses are the intentional legacy-name fallbacks (`BeginRunIfAllPlayersReady`) and the already-guarded `NRestSiteRoom.UpdateNavigation`.
- Playtested in-game on v0.111.0 (2026-08-23): mod loads clean and a multi-character run plays correctly.

## [v1.31] - 2026-07-27

First community-maintained release. The original author (liwenhao0427) discontinued
maintenance at v1.30 and gave written permission (2026-07-27, email) for this fork to
take over maintenance and distribution; they will cross-link this version from the
original Workshop item and video.

### Added
- Optional "ghost hands" combat overlay: shows every backgrounded character's current hand as rows of non-interactive cards behind and above the active character's hand. Toggle with `F8`; move the display at runtime with `Ctrl+Arrows` (`Ctrl+Shift+Arrows` for fine 4px steps). State, position and scale persist to `user://dual_role_adventure_settings.json` (edit `ghostHandsScale` there to resize; default 0.5). Card nodes are borrowed from and returned to the game's own `NodePool`.

### Changed
- Character switching is now bound to `Tab` (next) and `Shift+Tab` (previous). The legacy keys — `]` / `R` / `/` for next, `[` / `T` for previous — still work as aliases.
- Documentation translated to English; original Chinese documents archived under `docs/archive/`.

### Fixed
- Adapted to game v0.109.0 (2026-07-17); five compile-level API breaks since the v1.30 baseline:
  - `VoteToMoveToNextActAction` gained a required `currentActIndex` parameter; the act-change auto-ready patch now passes `RunState.CurrentActIndex`, mirroring the game's own call site.
  - `PotionFactory.CreateRandomPotionsOutOfCombat` now returns `IEnumerable<PotionModel>`; the local merchant inventory rebuild materializes it with `.ToList()` like the game does.
  - `Controller` input constants were renamed (`joystick*` → `lStick*`, `dPad{East,West,North,South}` → `dPad{Right,Left,Up,Down}`); updated the gamepad axis router and the character-select hotkey hint icons.
  - `EventModel.GenerateInternalCombatState(runState)` was removed; rebuilding a non-shared combat-layout event room on character switch now calls `EventSynchronizer.GenerateInternalCombatStateIfNecessary(event)` instead.
- Local Multi-Control entry unreachable on fresh profiles: since v0.109.0, pressing Host with `Progress.NumberOfRuns == 0` skips the host submenu and immediately hosts a Standard online game, so the injected card never appeared. A new prefix on `NMultiplayerSubmenu.OnHostPressed` routes fresh profiles through the host submenu (its Standard card keeps the one-click hosting behavior).

### Notes
- `NRestSiteRoom.UpdateNavigation` no longer exists in v0.109.0; the rest-site controller focus recovery already guarded that lookup with a null-conditional call, so it degrades to the mod's own focus-grab fallback.
- Static sweep of all string-based Harmony/reflection targets against decompiled v0.109.0 source: everything else resolves (the two `BeginRunIfAllPlayersReady` misses are the intentional legacy-name fallback legs).

## [v1.30] - 2026-06-19

Final release by the original author. (Summarized from the archived player-update history.)

### Fixed
- Adapted to the game's 1.0 release: treasure rooms no longer black-screen (the removed `IsSinglePlayerOrFakeMultiplayer` API is no longer called; the chest gesture layer works with the new vote structure, with a focus guard for first-frame relic nodes).
- Shop inventory switching adapted to the new `Inventories` structure; ESC quick-restart moved to the release version's load method.
- Loading a multi-character save resumes correctly (`BeginRunForAllPlayersIfAllReady` with a reflection fallback to the legacy `BeginRunIfAllPlayersReady`).
- Reward synchronizer local-player checks (`RewardsSetSynchronizer`) are re-synced on character switch, fixing "clicked a relic reward, nothing happened" in the beta.

## [v1.17] - 2026-03-28

### Changed
- Reworked the loot phase: rewards are generated independently per character, then presented as one combined list with a per-character prefix label.
- Relic-doubling effects, shop-quality factors, and hunt-style card effects now apply per owning character.
- Removed the old resource-mirroring logic; relic/potion/gold mirroring in loot scenes is suppressed by the aggregated flow.

## [v1.10] - 2026-03-22

### Fixed
- Vakuu auto-switch could miss its trigger: added a per-frame fallback that switches to the next controllable non-Vakuu character when no Vakuu character has a playable card.
- Standardized the English spelling `Vakuu`.

### Changed
- Vakuu toggle hint text unified across mouse and controller paths, localized in Chinese and English (single: "Vakuu will control Player X"; all: "Vakuu will control all characters").

## [v1.09] - 2026-03-21

### Added
- Controller combos on the character-select screen: `Y` toggles Vakuu for the highlighted character, `LT + Y` toggles all.
- Controller hotkey hint icons on the select screen (`LT + D-pad`, `Y`, `LT + Y`), shown only in controller mode like the base game.
- Full LT-combo input chain: while LT is held, native controller input is intercepted; on release, the original LT action replays only if no combo was used.

## [v1.06] - 2026-03-20

### Changed
- Potions are now maintained per character instead of being pinned to slot 1.
- Removed the special "+2 initial potion slots" rule; potion slots match online multiplayer behavior.
- The top potion bar follows the currently controlled character after switching and stays directly usable.

## [v1.05] - 2026-03-20

### Fixed
- Removed a duplicate copy path in the treasure chest patch that could double-copy in a single settlement.
- Chest relic copying now de-duplicates against already-owned relics.
- Treasure-map settlement handled once for the whole party, with automatic view switching during Vakuu flows.

## [v0.1.9] - 2026-03-15

### Fixed
- Rest sites no longer occasionally auto-upgrade a random card and end without manual selection; manual card selection outside combat restored.
- Rest sites run strictly serially: each character chooses once before the site ends — no more skipped characters.
- Event branches that upgrade/remove cards process every unfinished character with the same option, one by one.
- Mouse visibility restored after switching characters at a treasure chest.

## [v0.1.3] - 2026-03-15

### Changed
- Combat character-switch buttons redesigned as pure icons with scaling and right-side mirroring.
- Character-select 2x2 button group rearranged to match combat-screen interaction style.
- Multiple rounds of screenshot-driven tuning: arrow positions, margins, horizontal spacing, readability.

## [v0.1.2] - 2026-03-14

### Changed
- Release process upgraded to support "fast releases" (publish directly from existing artifacts in the project root).

## [v0.1.1-clearable] - 2026-03-14

### Fixed
- Combat top-bar display glitch on entering combat.
- Shared-event auto-voting flow blockage.

## [v0.1.0-initial-usable] - 2026-03-13

### Added
- Minimal usable loop for local multi-control.
- Basic input switching, key synchronization chains, and the core patch framework.

[Unreleased]: https://github.com/GuyGinat/STS2_DualRoleAdventure/compare/v1.31...HEAD
[v1.31]: https://github.com/GuyGinat/STS2_DualRoleAdventure/releases/tag/v1.31
[v1.30]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v1.30
[v1.17]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v1.17
[v1.10]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v1.10
[v1.09]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v1.09
[v1.06]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v1.06
[v1.05]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v1.05
[v0.1.9]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v0.1.9
[v0.1.3]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v0.1.3
[v0.1.2]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v0.1.2
[v0.1.1-clearable]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v0.1.1-clearable
[v0.1.0-initial-usable]: https://github.com/liwenhao0427/STS2_DualRoleAdventure/releases/tag/v0.1.0-initial-usable
