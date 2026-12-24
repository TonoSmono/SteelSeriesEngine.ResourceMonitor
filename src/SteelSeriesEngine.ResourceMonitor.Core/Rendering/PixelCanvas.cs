using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Rendering;

public sealed class PixelCanvas
{
    private readonly bool[] _pixels;

    public int Width { get; }
    public int Height { get; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }

    public PixelCanvas(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Wymiary ekranu muszą być dodatnie.");

        Width = width;
        Height = height;
        _pixels = new bool[width * height];
    }

    public void Clear(bool value = false) => Array.Fill(_pixels, value);

    public void SetPixel(int x, int y, bool on = true)
    {
        int px = x + OffsetX;
        int py = y + OffsetY;
        if ((uint)px < (uint)Width && (uint)py < (uint)Height)
            _pixels[py * Width + px] = on;
    }

    public bool GetPixelRaw(int x, int y)
    {
        if ((uint)x < (uint)Width && (uint)y < (uint)Height)
            return _pixels[y * Width + x];
        return false;
    }

    public void Invert()
    {
        for (int i = 0; i < _pixels.Length; i++)
            _pixels[i] = !_pixels[i];
    }

    public void DrawHLine(int x, int y, int length, bool on = true)
    {
        for (int i = 0; i < length; i++)
            SetPixel(x + i, y, on);
    }

    public void DrawDottedHLine(int x, int y, int length, bool on = true)
    {
        for (int i = 0; i < length; i += 2)
            SetPixel(x + i, y, on);
    }

    public void DrawVLine(int x, int y, int length, bool on = true)
    {
        for (int i = 0; i < length; i++)
            SetPixel(x, y + i, on);
    }

    public void DrawRect(int x, int y, int w, int h, bool on = true)
    {
        if (w <= 0 || h <= 0) return;
        DrawHLine(x, y, w, on);
        DrawHLine(x, y + h - 1, w, on);
        DrawVLine(x, y, h, on);
        DrawVLine(x + w - 1, y, h, on);
    }

    public void FillRect(int x, int y, int w, int h, bool on = true)
    {
        for (int row = 0; row < h; row++)
            for (int col = 0; col < w; col++)
                SetPixel(x + col, y + row, on);
    }

    public void DrawLine(int x0, int y0, int x1, int y1, bool on = true)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;

        while (true)
        {
            SetPixel(x0, y0, on);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    public void DrawProgressBar(int x, int y, int width, int height, double percent)
    {
        if (width < 4 || height < 3) return;
        DrawRect(x, y, width, height, true);

        double clamped = Math.Clamp(percent, 0, 100);
        int innerW = width - 2;
        int innerH = height - 2;
        int fillW = (int)Math.Round(innerW * clamped / 100.0);

        if (fillW > 0 && innerH > 0)
            FillRect(x + 1, y + 1, fillW, innerH, true);
    }

    public void DrawSparkline(int x, int y, int width, int height, double[] samples, SparklineStyle style, double? fixedMax = null)
    {
        if (width < 6 || height < 6) return;
        DrawRect(x, y, width, height, true);

        if (samples.Length == 0)
            return;

        int innerX = x + 1;
        int innerY = y + 1;
        int innerW = width - 2;
        int innerH = height - 2;

        // Without a known maximum leave some headroom, so a steady value does not fill the whole box
        double maxVal = fixedMax ?? Math.Max(1.0, samples.Max() * 1.25);
        double minVal = fixedMax.HasValue ? 0.0 : Math.Min(0.0, samples.Min());
        if (Math.Abs(maxVal - minVal) < 0.001)
            maxVal = minVal + 1.0;

        int count = Math.Min(samples.Length, innerW);
        int startIndex = samples.Length - count;

        if (style == SparklineStyle.Bars)
        {
            int barWidth = count > 0 ? Math.Max(1, innerW / Math.Max(1, Math.Min(samples.Length, 30))) : 1;
            int maxBars = Math.Max(1, innerW / (barWidth + 1));
            int barCount = Math.Min(samples.Length, maxBars);
            int barStart = samples.Length - barCount;

            for (int i = 0; i < barCount; i++)
            {
                double norm = Math.Clamp((samples[barStart + i] - minVal) / (maxVal - minVal), 0, 1);
                int barH = (int)Math.Round(norm * innerH);
                int bx = innerX + innerW - (barCount - i) * (barWidth + 1);
                if (barH > 0)
                    FillRect(bx, innerY + innerH - barH, barWidth, barH, true);
            }
            return;
        }

        int innerBottom = innerY + innerH - 1;

        if (count == 1)
        {
            double norm = Math.Clamp((samples[startIndex] - minVal) / (maxVal - minVal), 0, 1);
            int py = innerBottom - (int)Math.Round(norm * (innerH - 1));
            if (style == SparklineStyle.FilledArea)
                FillRect(innerX, py, innerW, innerBottom - py + 1, true);
            else
                DrawHLine(innerX, py, innerW, true);
            return;
        }

        int prevX = -1, prevY = -1;
        for (int i = 0; i < count; i++)
        {
            double norm = Math.Clamp((samples[startIndex + i] - minVal) / (maxVal - minVal), 0, 1);
            int px = innerX + (int)Math.Round(i * (double)(innerW - 1) / (count - 1));
            int py = innerBottom - (int)Math.Round(norm * (innerH - 1));

            if (style == SparklineStyle.FilledArea)
            {
                if (prevX >= 0 && px > prevX)
                {
                    int span = px - prevX;
                    for (int col = prevX; col <= px; col++)
                    {
                        double t = (double)(col - prevX) / span;
                        int interpY = (int)Math.Round(prevY + t * (py - prevY));
                        DrawVLine(col, interpY, innerBottom - interpY + 1, true);
                    }
                }
                else
                {
                    DrawVLine(px, py, innerBottom - py + 1, true);
                }
            }
            else
            {
                if (prevX >= 0)
                    DrawLine(prevX, prevY, px, py, true);
                else
                    SetPixel(px, py, true);
            }

            prevX = px;
            prevY = py;
        }
    }

    /// <summary>
    /// Packs the 1-bit canvas into SteelSeries GameSense format:
    /// row-major from top-left, 1 = white, 0 = black, MSB-first (bit 7 = leftmost pixel).
    /// </summary>
    public byte[] ToGameSenseBytes()
    {
        int totalPixels = Width * Height;
        int byteCount = (totalPixels + 7) / 8;
        var bytes = new byte[byteCount];

        for (int i = 0; i < totalPixels; i++)
        {
            if (_pixels[i])
            {
                int byteIndex = i >> 3;
                int bitMask = 0x80 >> (i & 7);
                bytes[byteIndex] |= (byte)bitMask;
            }
        }

        return bytes;
    }

    /// <summary>
    /// Converts the canvas to BGRA32 bytes for direct display in WPF WriteableBitmap.
    /// </summary>
    public byte[] ToBgra32(uint onColor = 0xFFFFFFFF, uint offColor = 0xFF0A0D12)
    {
        var buffer = new byte[Width * Height * 4];
        for (int i = 0; i < _pixels.Length; i++)
        {
            uint color = _pixels[i] ? onColor : offColor;
            int offset = i * 4;
            buffer[offset] = (byte)(color & 0xFF);             // B
            buffer[offset + 1] = (byte)((color >> 8) & 0xFF);  // G
            buffer[offset + 2] = (byte)((color >> 16) & 0xFF); // R
            buffer[offset + 3] = (byte)((color >> 24) & 0xFF); // A
        }
        return buffer;
    }
}
