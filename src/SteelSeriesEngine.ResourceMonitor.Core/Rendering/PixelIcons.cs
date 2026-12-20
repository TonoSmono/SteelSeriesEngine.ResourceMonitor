using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Rendering;

/// <summary>
/// Hand-crafted 7x7 monochrome pixel icons for crisp OLED rendering.
/// </summary>
public static class PixelIcons
{
    public const int IconSize = 7;

    private static readonly Dictionary<PixelIconType, byte[]> Icons = new()
    {
        [PixelIconType.Cpu] =
        [
            0b0101010,
            0b0111110,
            0b1100011,
            0b0101010,
            0b1100011,
            0b0111110,
            0b0101010
        ],
        [PixelIconType.Gpu] =
        [
            0b1111111,
            0b1001001,
            0b1010101,
            0b1001001,
            0b1111111,
            0b0010100,
            0b0010100
        ],
        [PixelIconType.Ram] =
        [
            0b1111111,
            0b1010101,
            0b1010101,
            0b1111111,
            0b0101010,
            0b0101010,
            0b0000000
        ],
        [PixelIconType.Thermometer] =
        [
            0b0011000,
            0b0010100,
            0b0010100,
            0b0011100,
            0b0111110,
            0b0111110,
            0b0011100
        ],
        [PixelIconType.NetworkDown] =
        [
            0b0001000,
            0b0001000,
            0b0001000,
            0b1001001,
            0b0101010,
            0b0011100,
            0b0001000
        ],
        [PixelIconType.NetworkUp] =
        [
            0b0001000,
            0b0011100,
            0b0101010,
            0b1001001,
            0b0001000,
            0b0001000,
            0b0001000
        ],
        [PixelIconType.Storage] =
        [
            0b0111110,
            0b1000001,
            0b1000001,
            0b1111111,
            0b1010001,
            0b1000001,
            0b0111110
        ],
        [PixelIconType.Fan] =
        [
            0b0110000,
            0b0110011,
            0b0001011,
            0b0011100,
            0b1101000,
            0b1100110,
            0b0000110
        ],
        [PixelIconType.Clock] =
        [
            0b0011100,
            0b0100010,
            0b1001001,
            0b1001101,
            0b1000001,
            0b0100010,
            0b0011100
        ],
        [PixelIconType.Battery] =
        [
            0b0011100,
            0b0111110,
            0b0100010,
            0b0111110,
            0b0111110,
            0b0111110,
            0b0111110
        ],
        [PixelIconType.Alert] =
        [
            0b0001000,
            0b0010100,
            0b0011100,
            0b0101010,
            0b0101010,
            0b1000001,
            0b1111111
        ],
        [PixelIconType.Power] =
        [
            0b0001100,
            0b0011000,
            0b0111110,
            0b0001100,
            0b0011000,
            0b0110000,
            0b0100000
        ]
    };

    public static void Draw(PixelCanvas canvas, int x, int y, PixelIconType type, bool on = true)
    {
        if (type == PixelIconType.None || !Icons.TryGetValue(type, out var rows))
            return;

        for (int row = 0; row < IconSize; row++)
        {
            byte bits = rows[row];
            for (int col = 0; col < IconSize; col++)
            {
                if ((bits & (1 << (IconSize - 1 - col))) != 0)
                    canvas.SetPixel(x + col, y + row, on);
            }
        }
    }
}
