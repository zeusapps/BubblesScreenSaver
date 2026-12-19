# Tasks

## 1. The latch

- [x] 1.1 Add `internal static Stage Latch(Stage resolved, Stage current, bool inputSinceEntered, bool locked)` to `IdleController` as specified in design.md. Add `LatchTests` covering: a reason arriving at `Blackout` without input keeps `Blackout`; the same at `Bubbles` keeps `Bubbles`; input releases it; a lock releases it; advancement from a latched `Bubbles` to `Blackout` is still taken; from `Active` the result is `Resolve`'s unchanged. Verify with `dotnet test --filter LatchTests`.
- [x] 1.2 In `IdleController`, take `_stageBaseline = NativeInput.LastInputTick()` when `Enter` leaves `Active`, keep it through `Bubbles -> Blackout`, and clear it on entering `Active`. Verify that `dotnet build` succeeds.
- [x] 1.3 In `Tick`, pass `Resolve`'s result through `Latch` with `inputSinceEntered = LastInputTick() != _stageBaseline` and `SessionState.Locked`. Log once when the latch first holds a stage, naming the reason, e.g. `keeping Blackout: sound is playing began without input`. Verify that `dotnet test` passes, including `AppHoldTests` and `HoldOffMaskTests`, which are unchanged.

## 2. The lock gate

- [x] 2.1 Extract the lock decision into a pure predicate, `ShouldLock(reachedBlack, lockAfterBlackout, locked, inputSinceDark)`, beside `SessionLock`. Test it: no lock without input since the screen went dark, no lock when already locked, no lock without `reachedBlack`, and a lock on input after black. Verify with `dotnet test`.
- [x] 2.2 In `App.cs`, record `NativeInput.LastInputTick()` in the `WentDark` handler and call `ShouldLock` from `LeftDark` with `inputSinceDark = LastInputTick() != darkSince`. Keep the displays-first ordering. Verify that `dotnet build` succeeds and the existing comments still describe the code.

## 3. Docs and cleanup

- [x] 3.1 In the README's *Asking for a PIN* section, state that only coming back to the machine locks it, and that a sound or other hold-off during the blackout neither lights the screen nor locks it. Verify by reading the section.
- [x] 3.2 Delete `HANDOFF-hold-off-ends-blackout.md`, the untracked scratch note, which asks to be removed once a change exists. Verify that `git status` no longer lists it.

## 4. On the machine

- [x] 4.1 Run a debug build with `IdleSeconds`/`BlackoutSeconds` shortened and `LockAfterBlackout` and `PauseWhileAudioPlaying` on. Once at `Blackout`, play a delayed chime without touching input, e.g. a scheduled `SoundPlayer` from PowerShell. Verify in `%APPDATA%\Bubbles\log.txt` that a `keeping Blackout` line appears with no `ENTER Blackout -> Active` and no `session locked`. Then touch the mouse and verify that the desktop returns and the session locks.
- [x] 4.2 The case of a sound starting while the bubbles are showing is covered by `LatchTests` (`A_reason_arriving_at_the_artifacts_without_input_keeps_them`, `The_reason_still_blocks_the_next_stage`). The live test was dropped by decision on 2026-12-19, after 4.1 passed with a real notification.
