#nullable disable
namespace PalLib;

/// <summary>
/// The 256-entry palette that PALOLD.DLL keeps at dword_10010690 and hands to
/// IDirectDrawPalette::SetEntries (intpate).
///
/// Entries are kept in PALETTEENTRY order (peRed, peGreen, peBlue, peFlags) so
/// that the assembly's dword writes map one to one.  The presenter reads this
/// array every frame, which is how a palette change becomes visible without a
/// separate DirectDraw call.
/// </summary>
internal sealed class Palette
{
    public const int Count = 256;

    public readonly byte[] Entries = new byte[Count * 4];

    /// <summary>dword_1001000C05C in the original: set to 1 once entries are valid.</summary>
    public bool Initialized;

    /// <summary>dword_10011504 in the original: non-zero while the palette is all black.</summary>
    public bool AllBlack = true;

    public void Clear()
    {
        System.Array.Clear(Entries, 0, Entries.Length);
        Initialized = false;
        AllBlack = true;
    }

    public byte Red(int index) => Entries[index * 4 + 0];

    public byte Green(int index) => Entries[index * 4 + 1];

    public byte Blue(int index) => Entries[index * 4 + 2];
}
