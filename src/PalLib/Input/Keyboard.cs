#nullable disable
using System;
using SDL3;

namespace PalLib;

/// <summary>
/// DirectInput keyboard layer (byte_10010590 / byte_1000C070).
///
/// The original creates an IDirectInput device for GUID_SysKeyboard
/// (byte_1000B008), asks for the 256-byte DIK_* device state on every ReadKey
/// and maps scan codes to game key numbers through a 27-entry table.  SDL3
/// reports the same information as one byte per SDL scancode, so the only thing
/// that has to be translated is the scan code numbering; the game key table is
/// copied byte for byte out of PALOLD.DLL.
/// </summary>
internal static unsafe class Keyboard
{
    /// <summary>Size of the DirectInput keyboard state block (GetDeviceState(0x100)).</summary>
    public const int KeyCount = 256;

    /// <summary>byte_10010590 -- 256 DIK_* device states, 0x80 = pressed.</summary>
    public static readonly byte[] Raw = new byte[KeyCount];

    /// <summary>
    /// Scan codes held down by the automated checks (DebugApi.HoldKey) instead of
    /// a real keyboard.  DirectInput has no such channel, so this is test-only:
    /// Poll starts from this block and ORs the live SDL state on top.
    /// </summary>
    public static readonly byte[] Forced = new byte[KeyCount];

    /// <summary>dword_1000C04C -- the IDirectInput object created by InitInput.</summary>
    public static bool InputCreated;

    /// <summary>dword_1000C050 -- the keyboard device created by InitInput.</summary>
    public static bool DeviceCreated;

    /// <summary>CKey walks 0x1B entries of <see cref="KeyMap"/>.</summary>
    public const int MapCount = 0x1B;

    /// <summary>
    /// byte_1000C070 / byte_1000C071: 27 (scan code, game key) pairs.
    ///
    ///   01/01 52/01 38/01 1C/02 39/02 1D/02 9C/02 48/03 C8/03 50/04 D0/04
    ///   4B/05 CB/05 4D/06 CD/06 49/07 C9/07 51/08 D1/08 13/09 1E/0A 20/0B
    ///   12/0C 11/0D 10/0E 1F/0F 21/10
    /// </summary>
    public static readonly byte[] KeyMap =
    {
        0x01, 0x01, 0x52, 0x01, 0x38, 0x01, 0x1C, 0x02,
        0x39, 0x02, 0x1D, 0x02, 0x9C, 0x02, 0x48, 0x03,
        0xC8, 0x03, 0x50, 0x04, 0xD0, 0x04, 0x4B, 0x05,
        0xCB, 0x05, 0x4D, 0x06, 0xCD, 0x06, 0x49, 0x07,
        0xC9, 0x07, 0x51, 0x08, 0xD1, 0x08, 0x13, 0x09,
        0x1E, 0x0A, 0x20, 0x0B, 0x12, 0x0C, 0x11, 0x0D,
        0x10, 0x0E, 0x1F, 0x0F, 0x21, 0x10,
    };

    /// <summary>
    /// IDirectInputDevice8::GetDeviceState(0x100, byte_10010590).
    /// Reads the SDL3 keyboard state and rewrites it as DIK_* scan codes.
    /// </summary>
    public static void Poll()
    {
        Array.Copy(Forced, Raw, KeyCount);

        var state = SDL.GetKeyboardState(out var count);
        if (count > state.Length) count = state.Length;

        for (var scancode = 0; scancode < count; scancode++)
        {
            if (!state[scancode]) continue;

            var dik = ToDik(scancode);
            if (dik != 0) Raw[dik] = 0x80;
        }
    }

    /// <summary>
    /// SDL scancode -> DIK_* scan code.  Only the keys the game can possibly
    /// ask for are mapped; everything else stays 0 (never pressed).
    /// </summary>
    private static byte ToDik(int scancode)
    {
        // SDL_SCANCODE_1..SDL_SCANCODE_0 = 30..39 -> DIK_1..DIK_0 = 0x02..0x0B
        if (scancode >= 30 && scancode <= 38) return (byte)(0x02 + (scancode - 30));
        if (scancode == 39) return 0x0B;                        // 0

        // A..Z are split in three runs in DIK order, not SDL order.
        if (scancode >= 4 && scancode <= 12) return (byte)(0x1E + (scancode - 4));    // A..L
        if (scancode >= 26 && scancode <= 32) return (byte)(0x2C + (scancode - 26));  // Z..M
        if (scancode >= 20 && scancode <= 29) return (byte)(0x10 + (scancode - 20));  // Q..P

        switch (scancode)
        {
            case 40: return 0x1C;   // RETURN
            case 41: return 0x01;   // ESCAPE
            case 42: return 0x0E;   // BACKSPACE
            case 43: return 0x0F;   // TAB
            case 44: return 0x39;   // SPACE
            case 45: return 0x0C;   // MINUS
            case 46: return 0x0D;   // EQUALS
            case 47: return 0x1A;   // LEFTBRACKET
            case 48: return 0x1B;   // RIGHTBRACKET
            case 49: return 0x2B;   // BACKSLASH
            case 51: return 0x27;   // SEMICOLON
            case 52: return 0x28;   // APOSTROPHE
            case 53: return 0x29;   // GRAVE
            case 54: return 0x33;   // COMMA
            case 55: return 0x34;   // PERIOD
            case 56: return 0x35;   // SLASH
            case 57: return 0x3A;   // CAPSLOCK

            case 58: case 59: case 60: case 61: case 62:
            case 63: case 64: case 65: case 66: case 67:
                return (byte)(0x3B + (scancode - 58));          // F1..F10
            case 68: return 0x57;   // F11
            case 69: return 0x58;   // F12

            case 70: return 0xB7;   // PRINTSCREEN  (DIK_SYSRQ)
            case 71: return 0x46;   // SCROLLLOCK
            case 72: return 0xC5;   // PAUSE
            case 73: return 0xD2;   // INSERT
            case 74: return 0xC7;   // HOME
            case 75: return 0xC9;   // PAGEUP
            case 76: return 0xD3;   // DELETE
            case 77: return 0xCF;   // END
            case 78: return 0xD1;   // PAGEDOWN

            case 79: return 0xCD;   // RIGHT
            case 80: return 0xCB;   // LEFT
            case 81: return 0xD0;   // DOWN
            case 82: return 0xC8;   // UP

            case 83: return 0x45;   // NUMLOCKCLEAR
            case 84: return 0xB5;   // KP_DIVIDE
            case 85: return 0x37;   // KP_MULTIPLY
            case 86: return 0x4A;   // KP_MINUS
            case 87: return 0x4E;   // KP_PLUS
            case 88: return 0x9C;   // KP_ENTER

            case 89: return 0x4F;   // KP_1
            case 90: return 0x50;   // KP_2
            case 91: return 0x51;   // KP_3
            case 92: return 0x4B;   // KP_4
            case 93: return 0x4C;   // KP_5
            case 94: return 0x4D;   // KP_6
            case 95: return 0x47;   // KP_7
            case 96: return 0x48;   // KP_8
            case 97: return 0x49;   // KP_9
            case 98: return 0x52;   // KP_0
            case 99: return 0x53;   // KP_PERIOD

            case 224: return 0x1D;  // LCTRL
            case 225: return 0x2A;  // LSHIFT
            case 226: return 0x38;  // LALT
            case 228: return 0x9D;  // RCTRL
            case 229: return 0x36;  // RSHIFT
            case 230: return 0xB8;  // RALT

            default: return 0;
        }
    }
}
