using Bubbles.Session;

using Stage = Bubbles.Session.IdleController.Stage;

namespace Bubbles.Tests;

/// <summary>A hold-off stops a stage from starting; only input ends one that was reached.
///
/// Found from the log of a night when a notification chime arrived 535 s into a blackout. The
/// hold-off it raised took the overlay back to Active, LockAfterBlackout locked the session on
/// the way out, and the lock screen stayed lit until morning.</summary>
public sealed class LatchTests
{
    /// <summary>The whole path through the controller, minus the machine: what the hold-off
    /// permits, then what has already happened.</summary>
    private static Stage Next(
        Stage current, bool wantsBubbles, bool wantsBlackout, HoldOff held,
        bool input = false, bool locked = false) =>
        IdleController.Latch(IdleController.Resolve(wantsBubbles, wantsBlackout, held),
                             current, input, locked);

    private static readonly HoldOff Chime = HoldOff.Everything("sound is playing");

    [Fact]
    public void A_reason_arriving_at_blackout_without_input_keeps_blackout() =>
        Assert.Equal(Stage.Blackout, Next(Stage.Blackout, true, true, Chime));

    [Fact]
    public void A_reason_arriving_at_the_artifacts_without_input_keeps_them() =>
        Assert.Equal(Stage.Bubbles, Next(Stage.Bubbles, true, false, Chime));

    /// <summary>The hold-off discounts idle time while it is total, so the idle timer itself
    /// may fall back below a threshold with nobody touching anything. That is not input.</summary>
    [Fact]
    public void Idle_falling_back_under_a_hold_off_is_not_input() =>
        Assert.Equal(Stage.Blackout, Next(Stage.Blackout, false, false, Chime));

    [Fact]
    public void Input_still_ends_it()
    {
        // The input takes the idle timer to zero on the same tick, so nothing is wanted.
        Assert.Equal(Stage.Active, Next(Stage.Blackout, false, false, Chime, input: true));
        Assert.Equal(Stage.Active, Next(Stage.Bubbles, false, false, Chime, input: true));
        Assert.Equal(Stage.Active, Next(Stage.Blackout, false, false, HoldOff.None, input: true));
    }

    [Fact]
    public void A_lock_stands_it_down_without_input() =>
        Assert.Equal(Stage.Active, Next(Stage.Blackout, true, true, HoldOff.Everything("the session is locked"),
                                  locked: true));

    [Fact]
    public void The_reason_still_blocks_the_next_stage() =>
        Assert.Equal(Stage.Bubbles, Next(Stage.Bubbles, true, true, Chime));

    [Fact]
    public void A_latched_stage_still_advances_once_the_reason_allows_it()
    {
        Assert.Equal(Stage.Blackout, Next(Stage.Bubbles, true, true, HoldOff.None));

        // Music permits the blackout and withholds only the artifacts.
        Assert.Equal(Stage.Blackout, Next(Stage.Bubbles, true, true, HoldOff.ArtifactsOnly("music is playing")));
    }

    [Fact]
    public void A_reason_that_began_before_the_stage_still_holds_it_off()
    {
        Assert.Equal(Stage.Active, Next(Stage.Active, true, true, Chime));
        Assert.Equal(Stage.Active, Next(Stage.Active, true, false, Chime));
    }

    [Fact]
    public void From_active_it_is_resolve_unchanged()
    {
        foreach (var held in new[] { HoldOff.None, Chime, HoldOff.ArtifactsOnly("music is playing") })
        foreach (var bubbles in new[] { false, true })
        foreach (var black in new[] { false, true })
        {
            Assert.Equal(IdleController.Resolve(bubbles, black, held),
                         Next(Stage.Active, bubbles, black, held));
        }
    }
}
