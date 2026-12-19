# Design

## Context

`IdleController.Tick` runs every 400 ms. It recomputes `next = Resolve(wantsBubbles,
wantsBlackout, held)` and enters `next` whenever that differs from `Current`. `Resolve` depends
only on the current hold-off and idle time, so a reason that appears mid-stage pulls the overlay
straight back to `Active` (see proposal.md, Why).

The lock is requested in `App.cs`, in the `LeftDark` handler. It is gated on `reachedBlack`
(set by `WentDark`, so an interrupted Emission can't lock), on `LockAfterBlackout`, and on
`!SessionState.Locked`. Nothing in that gate records *why* the dark ended.

Input is already detected elsewhere by comparing `NativeInput.LastInputTick()` against a
baseline: the tray's forced stages arm `_forceBaseline` and cancel on the next change. The latch
uses the same technique.

A session lock reaches the overlay as the hold-off `"the session is locked"` from
`UserBusy.Evaluate`. That is how a lock from any route stands the blackout down today, and it
must keep doing so (spec: the session lock is the exception).

## Goals / Non-Goals

**Goals:**
- A reached stage is kept until `LastInputTick` changes or the session locks.
- `Resolve` stays the pure mapping that `AppHoldTests` and `HoldOffMaskTests` cover. The latch is a
  separate pure step that can be tested without a window.
- The lock gate checks input directly, not the latch, so it holds even if some future path
  leaves the dark without input.

**Non-Goals:**
- Changing `UserBusy`, `SoundWatch` or `IdleClock`.
- Doing anything about a lock screen that was already lit by another route.

## Decisions

### The latch is a floor applied after `Resolve`, in `Tick`

```
var resolved = Resolve(wantsBubbles, wantsBlackout, held);
var next = Latch(resolved, Current, inputSinceEntered, SessionState.Locked);

internal static Stage Latch(Stage resolved, Stage current, bool inputSinceEntered, bool locked) =>
    resolved < current && !inputSinceEntered && !locked ? current : resolved;
```

The enum is already ordered `Active < Bubbles < Blackout`. The floor never stops advancement:
when `Resolve` asks for a further stage, it is taken. A latched `Bubbles` therefore still reaches
`Blackout` once the reason allows it, and a reason that suppresses `Blackout` keeps the overlay at
`Bubbles` rather than at `Active`. Both behaviours match the spec scenarios.

*Alternative: change `Resolve` to take `Current`.* Rejected. It would mix "what the hold-off
permits" with "what has happened", and every existing `Resolve` test would need a stage argument
that means nothing to it.

*Alternative: latch only `Blackout`.* The handoff left this open. Latching both stages is the
consistent rule: the same chime during `Bubbles` hides the artifacts for about 35 s and then fades
them back in, which is the same unwatched flicker. This is a change in observable behaviour for
`Bubbles`, and the `Bubbles` scenario in the spec records it.

### `inputSinceEntered` comes from a baseline taken on leaving `Active`

`Enter` records `_stageBaseline = NativeInput.LastInputTick()` when it moves from `Active` to a
later stage, and keeps it through `Bubbles -> Blackout`, since no input occurred in between by
construction. Entering `Active` clears it. `inputSinceEntered` is `LastInputTick() !=
_stageBaseline`.

A changed tick, rather than `systemIdle` falling below some value, matches how the forced stages
already detect input. It needs no threshold and can't be confused by `IdleClock`'s discounting.

The input that ends the stage also takes `systemIdle` to about 0, so `Resolve` returns `Active` on
the same tick. The floor is released by `inputSinceEntered`, so the overlay leaves exactly when it
leaves today.

### The lock in `Latch` is read from `SessionState.Locked`, not from the hold-off's reason

Comparing reason strings would be fragile. The lock state is a boolean `UserBusy` already reads,
and passing it in keeps `Latch` pure.

### The lock gate compares input ticks across the dark

In `App.cs`, `WentDark` records `darkSince = NativeInput.LastInputTick()`. In `LeftDark`, the
condition becomes `reachedBlack && LockAfterBlackout && !SessionState.Locked &&
NativeInput.LastInputTick() != darkSince`. Once the latch is in, this condition is always true on
any `LeftDark` that follows reaching black, except a lock-route stand-down, which
`!SessionState.Locked` already excludes. It only matters if a future change adds a path out of the
dark that isn't input.

*Alternative: pass a cause on `LeftDark`.* Rejected. `OverlayWindow` doesn't know the cause, and
threading one through `SetBlackout` changes the overlay's API to carry a policy that belongs to
`App`.

### Accumulated hold-off time while latched is left alone

While a total hold-off holds during a latched stage, `IdleClock` keeps discounting, so computed
idle may fall back below a threshold. That doesn't matter: the floor holds the stage, and the
input that releases the floor also clears the tally (`Math.Min(_heldOffSeconds, systemIdle)`).
After a latched `Blackout`, the next countdown therefore starts from zero, exactly as it does now.

There is one visible consequence. If a sound holds during a latched `Bubbles` for long enough,
the discount can postpone the later move to `Blackout`, because time held off is not counted.
This is the existing rule for total hold-offs, and it errs towards fewer transitions.

## Risks / Trade-offs

- [A real presence signal that starts without input is now ignored mid-stage. For example, a
  call auto-answered while the artifacts show.] → Answering a call, starting playback and opening
  a window all involve input in practice. The lock exception covers the case that must never be
  ignored.
- [The baseline is missed if input lands between `Resolve` and `Enter`.] → Taking the baseline
  on entry can only include input that happened *before* the stage, which makes the next
  comparison report input sooner. That errs towards today's behaviour, not towards a stuck stage.
- [`LastInputTick` wraps after 49.7 days.] → It is compared for equality only, as
  `_forceBaseline` already does.
- [A stuck latch keeps an OLED black forever.] → That is the intended resting state. Input or a
  lock always releases it.

## Migration Plan

No settings or persisted state change. It ships in the next release. To roll back, revert the
commit.
