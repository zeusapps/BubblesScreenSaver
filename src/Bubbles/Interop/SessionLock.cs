using System.Runtime.InteropServices;

namespace Bubbles.Interop;

/// <summary>Hands the machine back to Windows' own lock screen.
///
/// Deliberately not a PIN box of our own. A prompt drawn by this app would be security
/// theatre: the overlay is click-through and does not hold the keyboard, so Alt+Tab, the task
/// manager, a remote session, or simply killing the process would all walk straight past it,
/// and it would have to hold a credential to check against. LockWorkStation puts the real
/// thing up -- the secure desktop, on which no ordinary process can draw or listen -- so what
/// unlocks the machine is whatever already unlocks it: PIN, password, or Windows Hello.</summary>
internal static class SessionLock
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

    /// <summary>Whether leaving the blackout should lock the session.
    ///
    /// Only when somebody came back: the screen genuinely reached black (an Emission cut short
    /// by input is not a blackout), the setting is on, the session is not already locked (a lock
    /// arriving by another route stands the blackout down through this same path), and there
    /// has been input since the screen went dark. That last one is what keeps a blackout ended
    /// by anything other than a person from locking the machine and lighting a sign-in screen
    /// nobody is in front of -- which this app cannot draw over to darken again.</summary>
    internal static bool ShouldLock(bool reachedBlack, bool lockAfterBlackout, bool locked,
                                    bool inputSinceDark) =>
        reachedBlack && lockAfterBlackout && !locked && inputSinceDark;

    /// <summary>Locks the session. Already-locked is not an error, and neither is a policy
    /// that forbids it -- there is nothing sensible to do about either but carry on.</summary>
    public static void Request()
    {
        try
        {
            if (LockWorkStation())
            {
                Diagnostics.Log("session locked");
                return;
            }

            Diagnostics.Log($"could not lock the session: {Marshal.GetLastWin32Error()}");
        }
        catch (Exception ex)
        {
            Diagnostics.Log($"could not lock the session: {ex.Message}");
        }
    }
}
