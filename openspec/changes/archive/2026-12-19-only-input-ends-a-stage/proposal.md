# Proposal

## Why

A notification chime during `Blackout` brings the desktop back. With `LockAfterBlackout` on, it
also locks the workstation and leaves the lock screen lit for the rest of the night. Logs from
2026-12-18 and 2026-12-19 show this twice: a sound starts with no input,
`UserBusy` holds off with "sound is playing", `Resolve` drops the overlay to `Active`,
`LeftDark` fires, and `LeftDark` locks the session. PowerToys Awake's `keepDisplayOn` then keeps
the lit lock screen from ever timing out.

Hold-offs exist because somebody is present. A reason that *starts* after 10 minutes with no
input is evidence of the opposite. The spec already keeps `Blackout` when music *stops*, but
nothing covers a reason that *begins* while a stage is showing.

## What Changes

- **A hold-off only stops a stage from starting.** Once `Bubbles` or `Blackout` has been reached,
  a reason that begins without input SHALL NOT pull the overlay back to an earlier stage. Only
  input ends a stage that was reached, as it does today. Hold-offs still stop the overlay from
  advancing further, for example from a latched `Bubbles` to `Blackout`.
- **The session lock is the one exception.** A locked session still stands the overlay down,
  because the overlay cannot draw on the secure desktop and must not keep monitors dimmed behind
  the sign-in screen.
- **The lock after blackout follows only input.** `LockAfterBlackout` SHALL request a lock only
  when the user's input ended the blackout, not whenever the screen had reached black. This is a
  safeguard: once the first change is in, no non-input exit should remain, but any future one
  still cannot lock.
- Side effects that go away: each chime showed the desktop for about 35 s, restored DDC/CI
  backlights, switched HDR back on, and then re-entered `Blackout`, sometimes with a second
  Emission.

Not changed: the `SoundWatch` grace period (shortening it would only shrink the symptom), and how
PowerToys Awake interacts with a lit lock screen. Bubbles can't influence that once the session is
locked, and the README already covers it.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `idle-hold-off`: stage resolution gains a latch, so a reached stage is kept until input or a
  session lock. It also gains a requirement that the lock after blackout follows only input.

## Impact

- `src/Bubbles/Session/IdleController.cs`: the latch in `Tick`, with an input baseline taken when
  a stage is entered. `Resolve` stays a pure mapping.
- `src/Bubbles/App.cs`: the `LeftDark` handler gates `SessionLock.Request()` on input having
  arrived since `WentDark`.
- `tests/Bubbles.Tests`: new tests for the latch rule and the lock gate.
- `README.md`: the *Asking for a PIN* section states that only coming back locks.
- No settings, no new dependencies, and no change to `UserBusy` or `IdleClock`.
