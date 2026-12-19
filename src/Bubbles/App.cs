using System.Windows;

using Bubbles.Displays;
using Bubbles.Interop;
using Bubbles.Keyboard;
using Bubbles.Overlay;
using Bubbles.Session;
using Bubbles.Zone;

namespace Bubbles;

public sealed class App : Application
{
    /// <summary>Set by --emission-demo: run one Emission straight away and quit, ignoring the
    /// idle timer entirely. Waiting for a real idle period makes the Emission almost impossible
    /// to test, since any stray mouse movement cancels it.</summary>
    public static bool EmissionDemo { get; set; }

    /// <summary>Walk through every weather state, with the cross-fades between them.</summary>
    public static bool WeatherDemo { get; set; }

    /// <summary>Set by --settings: open the settings window as soon as the tray is up.</summary>
    public static bool OpenSettings { get; set; }

    private SettingsHost _host = new(new Settings());
    private OverlayWindow? _overlay;
    private IdleController? _idle;
    private TrayIcon? _tray;
    private Updater? _updater;
    private DisplayBlackout? _displays;
    private KeyboardLighting? _keyboard;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Nothing here is a "main window" -- the app lives in the tray until told to quit.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // One instance for the life of the process, mutated in place. Everything below holds a
        // reference to it, so replacing it would leave those holders reading a copy that has
        // stopped changing.
        _host = new SettingsHost(Settings.Load());

        // Subscribe before anything can ask, so a lock is never missed.
        SessionState.Watch();

        _updater = new Updater(_host.Current);

        // A download staged since last time is swapped in now, before anything is on screen,
        // and the process relaunches into it.
        if (_host.Current.AutoUpdate)
        {
            _updater.Start();
            if (_updater.Staged is not null && _updater.SwapIn())
            {
                Shutdown();
                return;
            }
        }

        // An installation registered to start with Windows before there was a Start Menu entry
        // to go with it gets one now. A file existence check on every machine that already has
        // one, and nothing at all on a machine that does not start with Windows.
        Session.Startup.Reconcile();

        // Anything a previous run left dimmed or with HDR off goes back first.
        _displays = new DisplayBlackout(_host.Current);
        _displays.RecoverFromCrash();

        // And anything it left a keyboard in. Costs nothing on the overwhelming majority of
        // machines, where there is no record because the feature has never been on.
        _keyboard = new KeyboardLighting(_host.Current);
        _keyboard.RecoverFromCrash();

        _overlay = new OverlayWindow(_host.Current);
        // Whether the screen genuinely arrived at black, as opposed to an Emission that was
        // interrupted on the way there. LeftDark fires for both; the lock must only follow the
        // first, or walking in mid-animation would lock you out of your own machine.
        var reachedBlack = false;

        // The last input as it stood when the screen reached black. Only input after it is
        // somebody coming back, and only somebody coming back may be asked for a PIN.
        var darkSince = 0u;

        _overlay.EmissionBegan += _keyboard.EmissionBegan;
        _overlay.EmissionFrame += _keyboard.Frame;
        _overlay.WeatherFrame += _keyboard.Weather;

        _overlay.WentDark += () =>
        {
            reachedBlack = true;
            darkSince = NativeInput.LastInputTick();
            _keyboard.WentDark();
            _displays.Enter();
        };

        _overlay.LeftDark += () =>
        {
            // Displays first, always. Locking before the backlight is back would leave the
            // sign-in screen too dark to read on a monitor that had been dimmed over DDC/CI --
            // and the lock screen is the one thing this app cannot draw over to explain itself.
            _displays.Leave();
            _keyboard.LeftDark();

            // Not if it is already locked: this same path runs when a lock arriving by any
            // other route stands the blackout down, and asking again would be noise. And not
            // unless somebody touched the machine: a blackout ended by anything else -- once,
            // a notification chime -- locked the session with nobody there and left the
            // sign-in screen lit until morning.
            if (SessionLock.ShouldLock(reachedBlack, _host.Current.LockAfterBlackout,
                                       SessionState.Locked,
                                       inputSinceDark: NativeInput.LastInputTick() != darkSince))
                SessionLock.Request();
            reachedBlack = false;
        };

        // The other way the screensaver ends: an artifacts stage the user came back to before it
        // ever reached black. The keyboard is taken there too, once keyboard weather is on, and
        // was owed back from a path that only LeftDark could reach -- so it was never given back
        // at all, and a Windows setting stayed changed for the rest of the run.
        //
        // Only the hand-back hangs off this. The workstation lock deliberately stays on LeftDark:
        // coming back to your desk must not be a way to lock your own machine.
        _overlay.LeftScreen += _keyboard.LeftDark;

        // The keyboard cannot be read, so it cannot be checked -- only asserted. These are the
        // moments worth asserting at: whatever else reasserts its own lighting tends to do it
        // when the session changes hands, when the machine resumes, or when the displays are
        // reconfigured. Costs nothing on a machine that never borrows a keyboard.
        MachineEvents.Disturbed += _keyboard.Disturbed;
        MachineEvents.Watch();

        _overlay.Show();                       // creates the HWND so the Win32 setup can run
        _overlay.HideBubbles(immediate: true); // ...then gets out of the way until you go idle

        _idle = new IdleController(_host.Current, _overlay);

        // The fan-out lives here now, so that every editor of settings -- the tray menu and the
        // settings window alike -- reaches all three by one path.
        _host.Listen(_overlay.Apply);
        _host.Listen(_idle.Apply);
        _host.Listen(_updater.Apply);

        _tray = new TrayIcon(_host, _overlay, _idle, _updater, Shutdown);

        if (OpenSettings) _tray.ShowSettings();

        if (EmissionDemo)
        {
            RunEmissionDemo();
            return;
        }

        if (WeatherDemo)
        {
            RunWeatherDemo();
            return;
        }

        _idle.Start();
    }

    /// <summary>Shows the artifacts, runs one Emission, then quits. The idle controller is
    /// never started, so nothing the user does interrupts it.</summary>
    private void RunEmissionDemo()
    {
        if (_overlay is null) return;

        _overlay.ShowBubbles();

        var toEmission = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.5),
        };
        toEmission.Tick += (_, _) =>
        {
            toEmission.Stop();
            _overlay.SetBlackout(true);
        };
        toEmission.Start();

        var toExit = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(24),
        };
        toExit.Tick += (_, _) =>
        {
            toExit.Stop();
            Shutdown();
        };
        toExit.Start();
    }

    /// <summary>Shows the artifacts and walks through the four weather states, cross-fading
    /// between them, then quits.
    ///
    /// Weather changes about once a minute in normal use, which is right for a screensaver and
    /// useless for looking at it: four states and the fades between them would take five minutes
    /// of sitting still. This holds each for a few seconds instead. The fades are the real ones,
    /// run at the real length -- they are half of what there is to judge.</summary>
    private void RunWeatherDemo()
    {
        if (_overlay is null) return;

        _overlay.ShowBubbles();

        var order = new[] { Weather.Clear, Weather.Fog, Weather.Rain, Weather.Storm, Weather.Clear };

        // A family per state, so the demo shows the tints changing as well as the weather. In
        // use a tint holds for twenty-five seconds and only moves when the field swings by three
        // artifacts, which is the same reason the states are pinned here rather than waited for.
        var tints = new[]
        {
            Anomaly.Chemical, Anomaly.Electrical, Anomaly.Thermic, Anomaly.Gravitational, Anomaly.Chemical,
        };

        var tinted = -1;

        // Long enough that the storm shows lightning. Ambient strikes are seconds apart, so a
        // five-second hold could pass without one and the state looked like plain rain.
        const double hold = 9.0;
        var fade = WeatherCycle.CrossFade;
        var step = hold + fade;

        var clock = System.Diagnostics.Stopwatch.StartNew();

        var tick = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50),
        };

        tick.Tick += (_, _) =>
        {
            var at = clock.Elapsed.TotalSeconds;
            var index = (int)(at / step);

            if (index >= order.Length - 1)
            {
                tick.Stop();
                Shutdown();
                return;
            }

            var into = at - index * step;

            // Held, then faded into the next. Progress is of the incoming state, matching what
            // the cycle reports, so the overlay is driven exactly as it is in normal use.
            var progress = into <= hold ? 1 : Math.Clamp((into - hold) / fade, 0, 1);

            var to = progress >= 1 ? order[index] : order[index + 1];
            Weather? from = progress >= 1 ? null : order[index];

            _overlay.PinWeather(to, from, progress);

            // Handed over at the same moment the state is, so the two cross-fades run together
            // -- which is the case the two-live-sheets limit exists for.
            if (index != tinted)
            {
                tinted = index;
                _overlay.PinFamily(tints[index]);
            }
        };

        tick.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Never leave somebody with a dark monitor, HDR off, or a black keyboard, because this
        // app went away.
        _displays?.Leave();
        _keyboard?.Dispose();

        _idle?.Dispose();
        _updater?.Dispose();
        _tray?.Dispose();
        _overlay?.Close();
        _host.Save();
        base.OnExit(e);
    }
}
