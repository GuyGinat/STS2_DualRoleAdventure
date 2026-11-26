# Known Issues & Requests

Status as of 2026-11-26 (post-v1.33; unreleased work adapted to game v0.114.0 and smoke-tested on it 2026-11-26: Host card, combat, turn-start relic picks, rewards, shop, treasure, cross-character selection potions, rest site; full script: `docs/test-plan-v1.34.md`). The four issues
carried over from the original author's notes were re-audited against the current
code; two were already resolved by earlier redesigns.

## Open — needs reporter logs / repro

### A. Black screen + hard lock in the room after a rest site (Workshop, 2026-08-26, v0.111)
Reporter: 萧统. No log yet. The mod's rest-site option flow (RestSitePatch) traces clean;
suspects are the next-room transition (map vote → room build) or an event room rebuild.
Ask for `%APPDATA%/SlayTheSpire2/logs/godot.log` and whether it happens at every campfire.

### B. Selection-type potions used cross-character do nothing (Workshop, 2026-08-29, v0.111)
Reporter: LH. Slot 2 uses a choose-a-card potion (e.g. Droplet of Precognition / Liquid
Memories, `TargetType.AnyPlayer`) on slot 1 → no effect; on self it works.
**2026-11-26:** both potions worked cross-character in the v0.114 smoke test (P2 → P1). Close if no new report after v1.34.
Static trace of the whole pipeline finds every known hole already patched:
- `CardSelectCmd.ShouldSelectLocalCard` → forced local for all local characters (CardSelectCmdPatch)
- `PlayerChoiceSynchronizer.SyncLocalChoice` → sender/context switched to the choosing player (PlayerChoiceContextPatch)
- `GameActionPlayerChoiceContext/HookPlayerChoiceContext.SignalPlayerChoiceEnded` → resume forced unconditionally
- Host-side `RequestResumeActionAfterPlayerChoice` → resumes with no owner validation
**Reproduced 2026-09-21** (maintainer playtest): Droplet used by slot 2 on slot 1 reserves a choice id for
the target, then the action finishes immediately — no pause, no pick screen, no error. The game's
TaskHelper.RunSafely drops OperationCanceledException silently; potion diagnostics
(PotionOnUseDiagnosticsPatch, watchdog) now log how OnUse ended, with the stack. Next run pins it.
So the failure is somewhere runtime-only; UsePotionActionWatchdogPatch should log
"药水动作等待选择超过2000ms" if the action stalls. Need the reporter's log. Also verify
where the selected card lands (it goes to the TARGET's hand, which is backgrounded —
could read as "no effect" if the user doesn't switch).

### C. Heir skipped a draw step in the final-act Queen fight (Workshop, 2026-08-29, v0.111)
Reporter: LH. After Torch Head died, one turn the Heir (many powers active) drew nothing;
hand held a single Spectral colorless. Unclear if mod-related (turn mirroring) or a game
quirk. Needs repro/log; check CombatManagerReadyEnemyTurnPatch interplay with extra-turn
players (`CombatTurnState.PlayersTakingExtraTurn`) if it recurs.

### ~~H. Top-bar gold count-down animation lost~~ (maintainer playtest, 2026-09-21; FIXED in repo, unreleased)
Every switch called `NTopBarGold.Initialize(player)` (LocalMultiControlRuntime
RefreshTopBarForControlledPlayer), which adds another `GoldChanged` subscription and never removes the
old ones. Mirrored gold changes then fire the label once per subscription; the 2nd+ call computes a
delta of 0, zeroing `_additionalGold` and ending the running count animation. Fixed by
LocalTopBarRebindHygiene (detaches stale gold/HP handlers from every player before re-binding).

### I. Shared-choice events: other characters miss rewards / event gets stuck (Workshop, 2026-11-02, Doggo)
- Crystal Sphere: when one character makes a choice, the others get no chest/gold and no reveal of their own.
- Lantern Key, Jungle Maze Adventure: the event can't proceed when two characters pick the same option.
Suspect: the single-event-flow path (EventSynchronizerPatch forces the primary player as sender for shared
events; Crystal Sphere rewards go through OneOffSynchronizer.DoLocalCrystalSphereRewards for one owner).
`EventSynchronizer.ChooseOptionForEvent` changed in v0.114.0; re-check against the new code first.

### J. Potions thrown at a teammate only work if you switch to them first (Workshop, 2026-11-02, Doggo)
Same family as B. Repro from the report: use the potion on another character, then switch to that character
before it lands, and it works.

### ~~K. Gambling Chip / Toasty Mittens only work for the controlled character~~ (Workshop, 2026-11-02; FIXED and playtested 2026-11-26, unreleased)
Two causes. Start-of-turn hand selection opened on the controlled character's hand; and on v0.114 a background
character's turn-start choice was never queued (HookPlayerChoiceContext treated it as a remote player's).
HookPlayerChoiceContextBegunPatch (PlayerChoiceContextPatch.cs) marks local choosers as local and switches to them
when their choice starts. Verified: Gambling Chip on P1 + Toasty Mittens on P2 both prompt on the right hand.

### M. Log error after taking merged rewards (maintainer playtest, 2026-11-26, v0.114)
`All rewards have been taken, but the rewards set is not complete on the backend!` from
`NRewardsScreen.UpdateScreenState`, reached via `NRewardButtonMergedRewardSelectPatch.SelectMergedRewardAsync`.
The screen's own rewards set is not marked complete in `RewardsSetSynchronizer` when rewards are taken through the
merged (all-characters) screen. No visible effect in the playtest; watch Restart Room / Continue on a rewards screen.

## Feature requests

### L. Tell apart copies of the same character; readable enemy debuff counters (Workshop, 2026-11-02, Doggo)
QOL: distinguish two copies of the same character (tint or number), and show counters like the Act 2 worm
boss's Quicksand and Infested Prism's Tainted more clearly. Osty HP part is done (G).


### D. Keyboard controls one character, gamepad the other (Workshop, 2026-08-25)
Large: needs per-device input routing to different characters. The mod already has a
gamepad axis router; not started.

## Fixed in repo, unreleased (needs playtest: `docs/test-plan-v1.34.md`)

### ~~E. Cards disappear from hand after switching in combat~~ (Workshop, 2026-09-06, Vanrutodevo)
Hand rebuild leaked/duplicated card nodes; pile-screen workaround flushed the node pool. Fixed in
LocalMultiControlRuntime (in-flight switch guard, no double nodes, old nodes recycled) and
NPlayerHandAddGuardPatch. Test plan §1.

### ~~F. Restart Room on the card-selection screen → black screen~~ (Workshop, 2026-09-03)
Merged reward offer awaited the rewards screen inside NGame.LoadRun, so FadeIn never ran
(v1.33 regression). Fixed in CombatRoomOfferRewardsPatch + LocalQuickRestartLoader. Test plan §3.

### ~~G. Osty HP visible for every Necrobinder~~ (Workshop request, 2026-09-06)
Party status now also shows backgrounded characters' pets. Test plan §2.

## Resolved by re-audit (needs playtest confirmation only)

### ~~Issue 1: Extra card group after combat~~ (IMPLEMENTED, opt-in, unreleased)
Now generated inside CombatRoomOfferRewardsPatch for each character from the other
characters' pools. Off by default: set `"extraCrossCharacterCardReward": true` in
`user://dual_role_adventure_settings.json`. The original `AddExtraReward(otherPlayer, ...)`
approach failed because RewardsSet fetches ExtraRewards keyed by its own player.

### ~~Issue 2: Treasure chest deadlock~~ (RESOLVED by earlier redesign)
Current flow: per-character voting with auto-switch (TreasureRoomRelicSynchronizerPatch)
plus `_localPlayerId` re-sync on switch (LocalMultiControlRuntime:486). Vanilla's
IsSingleplayerOrFakeMultiplayer auto-random-vote path is inactive (loopback Type=Host), and
the old "pick while not active" crash is a benign warning in v0.111.

### ~~Issue 3: Potion bar purchase/display~~ (RESOLVED by earlier work)
NPotionContainerPatch is active again: the bar rebinds (holders rebuilt, events reconnected)
to the controlled character on Initialize/switch. Buying with slot 2 needs a playtest pass
to confirm gold deduction; if still broken, capture a log.

### ~~Issue 4: Potion targeting in combat~~ (PARTLY RESOLVED)
Buff (self-target) potions follow the controlled character (PotionManualUseTargetPatch).
Remaining piece is open item B above (cross-character selection potions).

### ~~Issue 5: Silken Tress — Glam enchant not applied~~ (FIXED in repo, unreleased)
Root cause: double reward generation. Fixed by CombatRoomOfferRewardsPatch (see CHANGELOG).
Verify: Neow → Silken Tress → first combat reward offers Glam cards.
