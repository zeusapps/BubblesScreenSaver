using Bubbles.Interop;

namespace Bubbles.Tests;

/// <summary>The lock after blackout is for somebody coming back to the machine. A blackout
/// that ends with nobody there must not lock it: the sign-in screen lights up, this app cannot
/// draw over it, and a display kept on by something else keeps it lit all night.</summary>
public sealed class LockGateTests
{
    [Fact]
    public void Coming_back_after_black_locks() =>
        Assert.True(SessionLock.ShouldLock(reachedBlack: true, lockAfterBlackout: true,
                                           locked: false, inputSinceDark: true));

    [Fact]
    public void No_input_since_the_screen_went_dark_does_not_lock() =>
        Assert.False(SessionLock.ShouldLock(reachedBlack: true, lockAfterBlackout: true,
                                            locked: false, inputSinceDark: false));

    [Fact]
    public void Already_locked_does_not_lock_again() =>
        Assert.False(SessionLock.ShouldLock(reachedBlack: true, lockAfterBlackout: true,
                                            locked: true, inputSinceDark: true));

    [Fact]
    public void An_emission_cut_short_does_not_lock() =>
        Assert.False(SessionLock.ShouldLock(reachedBlack: false, lockAfterBlackout: true,
                                            locked: false, inputSinceDark: true));

    [Fact]
    public void The_setting_off_does_not_lock() =>
        Assert.False(SessionLock.ShouldLock(reachedBlack: true, lockAfterBlackout: false,
                                            locked: false, inputSinceDark: true));
}
