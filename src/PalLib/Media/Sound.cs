#nullable disable
using System;
using System.IO;
using SDL3;

namespace PalLib;

/// <summary>
/// The DirectSound layer of PALOLD.DLL, rebuilt on one SDL3 audio stream.
///
/// The original keeps 512 independent <c>IDirectSoundBuffer</c> slots, each one
/// a whole WAV file loaded from the bank named by <c>PathName</c>, and plays at
/// most one instance of each.  Here the same 512 slots exist as sample arrays,
/// all mixed into a single 22050 Hz / mono / signed 8-bit SDL stream, which is
/// the format InitDSound forces on the primary buffer.
///
/// Two deliberate differences, both forced by the platform swap:
///
///   * a buffer is a plain byte array instead of a DirectSound buffer, so a WAV
///     whose format is not 8-bit mono 22050 Hz is converted once on load
///     (DirectSound would have resampled it inside the driver);
///   * "playing" means "the mixer still has samples left", there is no
///     GetStatus/Stop pair.
///
/// Everything the game can observe is preserved: which slot is loaded, the loop
/// byte each slot carries (FlushDSound keys off it), and that PlayDSound
/// restarts a slot from its first sample.
/// </summary>
internal static unsafe class Sound
{
    /// <summary>dword_10010D00[512] -- one secondary buffer per slot.</summary>
    public const int SlotCount = 512;

    /// <summary>InitDSound's SetFormat: 22050 Hz, 1 channel, 8 bit.</summary>
    public const int SampleRate = 22050;

    private sealed class Slot
    {
        /// <summary>Signed 8-bit mono samples at <see cref="SampleRate"/>.</summary>
        public byte[] Samples;

        public int Position;
        public bool Playing;

        /// <summary>byte_10010B00[slot] -- the loop flag LoadDSound stores.</summary>
        public byte LoopFlag;
    }

    private static readonly Slot[] Slots = new Slot[SlotCount];
    private static readonly object Gate = new object();

    private static IntPtr _stream;

    // SDL keeps the callback pointer for the lifetime of the stream, so the
    // delegate must stay rooted here.
    private static SDL.AudioStreamCallback _callback;

    private static readonly byte[] MixBuffer = new byte[1024];

    /// <summary>The game's sound bank; PALOLD.DLL calls it PathName.</summary>
    public static string BankPath = string.Empty;

    /// <summary>dword_1000C048 != 0 equivalent.</summary>
    public static bool Initialized => _stream != IntPtr.Zero;

    /// <summary>Number of slots that currently hold a loaded WAV.</summary>
    public static int LoadedCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < SlotCount; i++)
                if (Slots[i] != null && Slots[i].Samples != null) count++;

            return count;
        }
    }

    /// <summary>InitDSound @ 0x100015F8.</summary>
    public static int Init()
    {
        if (Initialized) return 0;

        for (var i = 0; i < SlotCount; i++)
        {
            Slots[i] ??= new Slot();
            Slots[i].Samples = null;
            Slots[i].Position = 0;
            Slots[i].Playing = false;
            Slots[i].LoopFlag = 0;
        }

        if (!SDL.InitSubSystem(SDL.InitFlags.Audio))
            return -1;

        var spec = new SDL.AudioSpec
        {
            Format = SDL.AudioFormat.AudioS8,
            Channels = 1,
            Freq = SampleRate,
        };

        _callback = MixCallback;

        _stream = SDL.OpenAudioDeviceStream(SDL.AudioDeviceDefaultPlayback, in spec, _callback, IntPtr.Zero);
        if (_stream == IntPtr.Zero)
        {
            _callback = null;
            return -1;
        }

        if (!SDL.ResumeAudioStreamDevice(_stream))
        {
            SDL.DestroyAudioStream(_stream);
            _stream = IntPtr.Zero;
            _callback = null;
            return -1;
        }

        return 0;
    }

    /// <summary>ShutdownDSound @ 0x1000151E.</summary>
    public static void Shutdown()
    {
        for (var i = 0; i < SlotCount; i++)
        {
            Slots[i] ??= new Slot();
            Slots[i].Samples = null;
            Slots[i].Playing = false;
            Slots[i].Position = 0;
            Slots[i].LoopFlag = 0;
        }

        if (_stream == IntPtr.Zero) return;

        // SDL_Quit (someone else may still call it) tears the audio subsystem
        // down with the stream, so only destroy what still exists.
        if ((SDL.WasInit(SDL.InitFlags.Audio) & SDL.InitFlags.Audio) != 0)
        {
            SDL.DestroyAudioStream(_stream);
            SDL.QuitSubSystem(SDL.InitFlags.Audio);   // pairs with Init's InitSubSystem
        }

        _stream = IntPtr.Zero;
        _callback = null;
    }

    /// <summary>
    /// LoadDSound @ 0x1000173F.  Returns 0 like the original (a negative value
    /// only for a corrupt RIFF header, where the original returns -1).
    /// </summary>
    public static int Load(int index, byte loop)
    {
        if (!Initialized) return 0;
        if (index < 0 || index >= SlotCount) return 0;

        var slot = Slots[index];

        if (slot.Samples == null)
        {
            var loaded = TryReadBankEntry(index, out var samples);
            if (!loaded) return -1;
            slot.Samples = samples;
        }

        slot.LoopFlag = loop;
        return 0;
    }

    /// <summary>PlayDSound @ 0x10001A0F.</summary>
    public static byte Play(int index, byte loop)
    {
        if (index < 0 || index >= SlotCount) return loop;

        var slot = Slots[index];
        if (slot == null) return loop;

        if (slot.Samples == null) Load(index, loop);

        if (slot.Samples != null)
        {
            lock (Gate)
            {
                // GetStatus & DSBSTATUS_PLAYING -> Stop + SetCurrentPosition(0),
                // then Play(0, 0, 0).
                slot.Position = 0;
                slot.Playing = true;
            }
        }

        slot.LoopFlag = loop;
        return loop;
    }

    /// <summary>FlushDSound @ 0x10001AD8: drop every slot not marked as looping.</summary>
    public static void Flush()
    {
        lock (Gate)
        {
            for (var i = 0; i < SlotCount; i++)
            {
                var slot = Slots[i];
                if (slot == null || slot.LoopFlag != 0) continue;

                slot.Samples = null;
                slot.Playing = false;
                slot.Position = 0;
            }
        }
    }

    /// <summary>True while the mixer still feeds this slot.</summary>
    public static bool IsPlaying(int index)
    {
        if (index < 0 || index >= SlotCount) return false;

        var slot = Slots[index];
        lock (Gate) return slot != null && slot.Playing;
    }

    // ------------------------------------------------------------------ bank ----

    /// <summary>
    /// One bank entry: a u32 offset table at the start of the file, then the
    /// WAV bytes of every sound back to back.  Entry i is {start, end}, both
    /// byte offsets, so the file is 4*(index+2) bytes of table at least.
    /// </summary>
    private static bool TryReadBankEntry(int index, out byte[] samples)
    {
        samples = null;

        if (string.IsNullOrEmpty(BankPath) || !File.Exists(BankPath)) return true;

        byte[] file;
        try
        {
            file = File.ReadAllBytes(BankPath);
        }
        catch (IOException)
        {
            return true;
        }

        var table = 4 * index;
        if (table + 8 > file.Length) return true;

        var start = BitConverter.ToUInt32(file, table);
        var end = BitConverter.ToUInt32(file, table + 4);

        if (end <= start || end > file.Length) return true;

        var size = (int)(end - start);
        var length = size;

        if (length < 12 ||
            file[start + 0] != (byte)'R' || file[start + 1] != (byte)'I' ||
            file[start + 2] != (byte)'F' || file[start + 3] != (byte)'F')
        {
            // The original bails out with -1 here, after leaking both the file
            // handle and the buffer.
            return false;
        }

        // fmt chunk payload is assumed at +20 (the original copies 16 bytes
        // from there), then the chunks are scanned for "data".
        var fmt = (byte*)0;
        var fmtBytes = new byte[16];
        if (length < 36) return false;
        Array.Copy(file, (int)start + 20, fmtBytes, 0, 16);

        var cursor = (int)(BitConverter.ToUInt32(file, (int)start + 16) + 20);
        while (true)
        {
            if (cursor + 8 > length) return false;

            var tag = (char)file[start + cursor] + "" + (char)file[start + cursor + 1] +
                      (char)file[start + cursor + 2] + (char)file[start + cursor + 3];

            if (tag == "data") break;

            var chunk = (int)BitConverter.ToUInt32(file, (int)start + cursor + 4);
            cursor += chunk + 8;
        }

        var dataSize = (int)BitConverter.ToUInt32(file, (int)start + cursor + 4);
        var dataOffset = (int)start + cursor + 8;
        if (dataOffset + dataSize > file.Length) dataSize = file.Length - dataOffset;
        if (dataSize <= 0) return true;

        var pcm = new byte[dataSize];
        Array.Copy(file, dataOffset, pcm, 0, dataSize);

        _ = fmt;

        samples = ConvertToDeviceFormat(pcm, fmtBytes);
        return true;
    }

    /// <summary>
    /// Turn a WAV payload into the 8-bit mono 22050 Hz samples the mixer wants.
    /// DirectSound accepted any PCM format and resampled in the driver; SDL is
    /// fed one fixed format, so the conversion happens here, once per load.
    /// </summary>
    private static byte[] ConvertToDeviceFormat(byte[] pcm, byte[] fmt)
    {
        var formatTag = BitConverter.ToUInt16(fmt, 0);
        var channels = BitConverter.ToUInt16(fmt, 2);
        var rate = (int)BitConverter.ToUInt32(fmt, 4);
        var bits = BitConverter.ToUInt16(fmt, 14);

        if (formatTag != 1 || channels == 0) return pcm;

        var frames = pcm.Length / (channels * (bits / 8));
        if (frames == 0) return Array.Empty<byte>();

        var mono = new byte[frames];

        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0;

            for (var channel = 0; channel < channels; channel++)
            {
                var offset = (frame * channels + channel) * (bits / 8);

                sum += bits switch
                {
                    8 => pcm[offset] - 128,
                    16 => BitConverter.ToInt16(pcm, offset) >> 8,
                    24 => (sbyte)pcm[offset + 2],
                    32 => BitConverter.ToInt32(pcm, offset) >> 24,
                    _ => 0,
                };
            }

            mono[frame] = (byte)(sbyte)(sum / channels);
        }

        if (rate == SampleRate || rate <= 0) return mono;

        var scaled = (int)((long)frames * SampleRate / rate);
        var resampled = new byte[scaled];

        for (var i = 0; i < scaled; i++)
        {
            var source = (int)((long)i * rate / SampleRate);
            if (source >= mono.Length) source = mono.Length - 1;
            resampled[i] = mono[source];
        }

        return resampled;
    }

    // ----------------------------------------------------------------- mixer ----

    /// <summary>The SDL_AudioStreamCallback: keep the device fed.</summary>
    private static void MixCallback(IntPtr userdata, IntPtr stream, int additionalAmount, int totalAmount)
    {
        var remaining = additionalAmount;

        while (remaining > 0)
        {
            var chunk = remaining < MixBuffer.Length ? remaining : MixBuffer.Length;

            MixInto(MixBuffer, chunk);
            SDL.PutAudioStreamData(stream, MixBuffer, chunk);

            remaining -= chunk;
        }
    }

    private static void MixInto(byte[] buffer, int count)
    {
        Array.Clear(buffer, 0, count);

        lock (Gate)
        {
            for (var i = 0; i < SlotCount; i++)
            {
                var slot = Slots[i];
                if (slot == null || !slot.Playing || slot.Samples == null) continue;

                var samples = slot.Samples;
                var position = slot.Position;
                var mixed = false;

                for (var n = 0; n < count; n++)
                {
                    if (position >= samples.Length)
                    {
                        // Play(0, 0, 0) means no DSBPLAY_LOOPING, so a finished
                        // buffer simply stops; the loop byte only survives for
                        // FlushDSound's benefit.
                        slot.Playing = false;
                        break;
                    }

                    var value = (sbyte)buffer[n] + (sbyte)samples[position++];

                    buffer[n] = (byte)(sbyte)(value > 127 ? 127 : value < -128 ? -128 : value);
                    mixed = true;
                }

                slot.Position = position;
                _ = mixed;
            }
        }
    }
}
