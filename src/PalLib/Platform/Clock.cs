#nullable disable
using System;
using System.Threading;

namespace PalLib;

/// <summary>
/// The multimedia timer PALOLD.DLL installs with timeSetEvent(10, 5, ...) plus
/// the frame counter it drives (dword_1000C058).
///
/// Two things happen on every tick: the frame counter advances (delay1/wtime
/// spin on it) and, once a palette exists, three small palette entry rings are
/// rotated every ten ticks so animated colours keep moving.  When an AVI is
/// playing the timer also polls MCI every hundred ticks to notice when the
/// movie ends.
/// </summary>
internal static class Clock
{
    /// <summary>dword_1000C058 -- advanced by TimerProc, reset by delay1/wtime.</summary>
    private static int frames;

    public static int Frames
    {
        get => Volatile.Read(ref frames);
        set => Volatile.Write(ref frames, value);
    }

    /// <summary>dword_1000C0A8 -- palette animation tick counter.</summary>
    private static int paletteTicks;

    /// <summary>dword_1000C0AC -- AVI status poll counter.</summary>
    private static int aviTicks;

    /// <summary>dword_1000C068 -- set while an AVI is playing (see PlayAvi).</summary>
    public static bool AviPlaying;

    /// <summary>
    /// dword_1000C06C -- not a plain flag.  PlayAvi stores -1 for an
    /// interruptible movie and 0 otherwise; TimerProc turns 0 into 1 on the
    /// first status poll, and sub_10001C3C only lets a key/click stop the movie
    /// while the value is exactly 1.  Keeping the raw int preserves that.
    /// </summary>
    public static int AviStarted;

    /// <summary>True while the multimedia timer is actually running.</summary>
    public static bool Active => timer != null;

    /// <summary>uTimerID != 0, i.e. settimer() has already been called once.</summary>
    private static bool timerArmed;

    private static Timer timer;

    /// <summary>
    /// settimer @ 0x100025DA: timeSetEvent(10 ms delay, 5 ms resolution,
    /// TimerProc, 0, TIME_PERIODIC), guarded by "uTimerID == 0".
    /// </summary>
    public static void Start()
    {
        if (timerArmed) return;

        timerArmed = true;
        timer = new Timer(OnTimer, null, 10, 10);
    }

    /// <summary>
    /// killtimer @ 0x1000260A: timeKillEvent(uTimerID) when it is non-zero.
    ///
    /// [ORIG-BUG] timeKillEvent does not clear uTimerID, so a later settimer()
    /// sees a "live" id and never re-arms the timer.  That wart is preserved:
    /// <see cref="timerArmed"/> is deliberately left set.
    /// </summary>
    public static void Stop()
    {
        if (!timerArmed) return;

        timer?.Dispose();
        timer = null;
    }

    private static void OnTimer(object state)
    {
        // The original callback is plain C running on a multimedia timer thread
        // and has no exception handling; a managed exception there would take
        // the process down, so it is swallowed instead.
        try
        {
            Tick();
        }
        catch (Exception)
        {
            // ignored
        }
    }

    /// <summary>TimerProc @ 0x1000243B.</summary>
    public static void Tick()
    {
        Interlocked.Increment(ref frames);

        // cmp dword_1000C05C, 0 -- the palette animation only runs after intpate.
        if (Screen.Palette.Initialized)
        {
            var previous = paletteTicks;
            paletteTicks++;

            // Note: "jl 10" tests the value *before* the increment, so the ring
            // turns on the 11th tick (~110 ms) and not on the 10th.
            if (previous >= 0x0A)
            {
                // cmp dword_1000C040, 0 -- the DirectDraw palette object.
                if (Screen.Initialized)
                {
                    paletteTicks = 0;

                    RotateEntries(240, 5);  // dword_10010690 + 0x3C0, 20 bytes
                    RotateEntries(246, 2);  // dword_10010690 + 0x3D8,  8 bytes
                    RotateEntries(249, 5);  // dword_10010690 + 0x3E4, 20 bytes

                    // IDirectDraw::WaitForVerticalBlank then
                    // IDirectDrawPalette::SetEntries(0, 240, 15, &entries[240]).
                    // The managed palette is read back by Display.Present, so
                    // there is nothing to upload here beyond the wait.
                    Screen.WaitForVerticalBlank();
                }
            }
        }

        // cmp dword_1000C068, 0
        if (AviPlaying)
        {
            var previous = aviTicks;
            aviTicks++;

            if (previous >= 0x64)
            {
                aviTicks = 0;
                PollAviStatus();
            }
        }
    }

    /// <summary>
    /// The MCI poll TimerProc performs every hundred ticks (about one second):
    /// promote the "started" marker from 0 to 1 and stop the movie once the
    /// avivideo driver no longer reports "playing".
    /// </summary>
    public static void PollAviStatus()
    {
        if (AviStarted == 0) AviStarted = 1;

        var status = Winmm.SendString("status avi mode", 0x0A);
        if (status != "playing") AviPlaying = false;
    }

    /// <summary>
    /// The memcpy/memcpy/store triple in TimerProc: move <paramref name="dwords"/>
    /// dwords one slot towards the front and put the first one after them.
    /// </summary>
    private static void RotateEntries(int firstEntry, int dwords)
    {
        var entries = Screen.Palette.Entries;
        var offset = firstEntry * 4;
        var bytes = dwords * 4;

        Span<byte> head = stackalloc byte[4];
        entries.AsSpan(offset, 4).CopyTo(head);
        entries.AsSpan(offset + 4, bytes).CopyTo(entries.AsSpan(offset));
        head.CopyTo(entries.AsSpan(offset + bytes));
    }
}
