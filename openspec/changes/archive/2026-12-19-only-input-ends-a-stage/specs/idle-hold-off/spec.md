## MODIFIED Requirements

### Requirement: A hold-off reason names which stages it suppresses

The system SHALL express every hold-off reason as the set of stages it suppresses, rather than
as a single veto that returns the overlay to `Active`.

A reason SHALL declare, independently, whether it suppresses `Artifacts` and whether it
suppresses `Blackout`. These are independent because the two stages answer different questions:
the artifacts are something drawn at somebody, and the blackout is the absence of anything
drawn at all. A reason may object to one and not the other, in either direction.

The stage SHALL be resolved as the furthest stage the idle timer asks for that is not
suppressed, falling back to `Active`. Suppressing a stage SHALL mean the overlay does not
advance to it. It SHALL NOT mean the overlay leaves a stage it has already reached: that is
governed by the requirement that only input ends a reached stage.

#### Scenario: A reason suppressing both stages
- **WHEN** a reason suppressing `Artifacts` and `Blackout` holds
- **AND** the overlay has not reached `Bubbles` or `Blackout` since the last input
- **THEN** the overlay SHALL be at `Active`, whatever the idle timer reads

#### Scenario: A reason suppressing only the artifacts
- **WHEN** a reason suppressing `Artifacts` but not `Blackout` holds
- **AND** the idle time has passed `IdleSeconds` but not `BlackoutSeconds`
- **AND** the overlay has not reached `Bubbles` since the last input
- **THEN** the overlay SHALL be at `Active`

#### Scenario: The same reason, once the blackout threshold passes
- **WHEN** a reason suppressing `Artifacts` but not `Blackout` holds
- **AND** the idle time has passed `BlackoutSeconds`
- **THEN** the overlay SHALL be at `Blackout`, having never shown the artifacts

#### Scenario: No reason at all
- **WHEN** no reason holds
- **THEN** the overlay SHALL advance by the idle timer alone

## ADDED Requirements

### Requirement: Only input ends a stage that was reached

Once the overlay has reached `Bubbles` or `Blackout`, the system SHALL keep it at that stage, or
let it advance further, until there is keyboard or mouse input. A hold-off reason that begins
while a stage is showing SHALL NOT, on its own, return the overlay to an earlier stage.

Hold-off reasons exist because somebody is present. A reason that begins after the idle
threshold has passed with no input is evidence of the opposite: a notification sound, a chime
from a scheduled task, or a player starting by itself. Returning to the desktop for it would
light an unwatched screen.

A reason that begins while a stage is showing SHALL still stop the overlay from advancing to a
stage that reason suppresses.

The session lock SHALL be the one exception. When the session is locked, the overlay SHALL
stand down whatever stage it had reached, because it cannot draw on the secure desktop and its
blackout must not keep monitors dimmed behind the sign-in screen.

This requirement SHALL take precedence over every other requirement of this capability that
places the overlay at `Active` while a reason holds, except the session lock.

#### Scenario: A reason begins while the screen is black
- **WHEN** the overlay is at `Blackout`
- **AND** a reason suppressing both stages begins, such as a notification sound
- **AND** there has been no input since the overlay left `Active`
- **THEN** the overlay SHALL remain at `Blackout`
- **AND** the desktop SHALL NOT be shown

#### Scenario: A reason begins while the artifacts are showing
- **WHEN** the overlay is at `Bubbles`
- **AND** a reason suppressing both stages begins
- **AND** there has been no input since the overlay left `Active`
- **THEN** the overlay SHALL remain at `Bubbles`

#### Scenario: The reason still blocks the next stage
- **WHEN** the overlay is at `Bubbles` and a reason suppressing `Blackout` begins without input
- **AND** the idle time passes `BlackoutSeconds` while that reason holds
- **THEN** the overlay SHALL remain at `Bubbles`
- **AND** it SHALL go to `Blackout` once the reason ends, if there is still no input

#### Scenario: Input still ends it
- **WHEN** the overlay is at `Blackout` and a reason began without input
- **AND** there is keyboard or mouse input
- **THEN** the overlay SHALL return to `Active`, as it does when no reason holds

#### Scenario: The session locks while the screen is black
- **WHEN** the overlay is at `Blackout`
- **AND** the session is locked by any route
- **THEN** the overlay SHALL leave `Blackout` and be at `Active`

#### Scenario: A reason that began before the stage
- **WHEN** a reason suppressing both stages holds before the idle threshold is reached
- **THEN** the overlay SHALL be at `Active`, as it is without this requirement

### Requirement: The lock after blackout follows only input

Where `LockAfterBlackout` is on, the system SHALL request a workstation lock when the user's
keyboard or mouse input ends a blackout that had reached black. It SHALL NOT request a lock when
the blackout ends for any other reason.

The lock is there for somebody coming back to the machine. A blackout that ends without anybody
coming back, such as one stood down by a lock that arrived another way or ended by any future
path that is not input, SHALL NOT lock the machine. A lock like that lights the sign-in screen
with nobody in front of it, and Bubbles cannot draw over the sign-in screen to darken it again.

#### Scenario: Coming back after the screen reached black
- **WHEN** `LockAfterBlackout` is on and the screen has reached black
- **AND** there is keyboard or mouse input
- **THEN** the session SHALL be locked

#### Scenario: A notification sound while the screen is black
- **WHEN** `LockAfterBlackout` is on and the screen has reached black
- **AND** a sound begins playing with no input
- **THEN** no request to lock the workstation SHALL be made

#### Scenario: The blackout ends without input
- **WHEN** `LockAfterBlackout` is on and the screen has reached black
- **AND** the blackout ends with no input since the screen reached black
- **THEN** no request to lock the workstation SHALL be made
