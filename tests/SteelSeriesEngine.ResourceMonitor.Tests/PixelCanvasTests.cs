using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Rendering;
using Xunit;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

public sealed class PixelCanvasTests
{
    [Fact]
    public void ToGameSenseBytes_128x40_Produces640Bytes_MsbFirst()
    {
        var canvas = new PixelCanvas(128, 40);
        // Set first 4 pixels of top row (0..3) => 0b1111_0000 = 0xF0 (240)
        canvas.SetPixel(0, 0, true);
        canvas.SetPixel(1, 0, true);
        canvas.SetPixel(2, 0, true);
        canvas.SetPixel(3, 0, true);

        // Set last pixel of first row (x=127, y=0) => byte index 15, LSB (0x01)
        canvas.SetPixel(127, 0, true);

        // Set first pixel of second row (x=0, y=1) => byte index 16, MSB (0x80)
        canvas.SetPixel(0, 1, true);

        byte[] packed = canvas.ToGameSenseBytes();

        Assert.Equal(640, packed.Length);
        Assert.Equal(0xF0, packed[0]);
        Assert.Equal(0x01, packed[15]);
        Assert.Equal(0x80, packed[16]);
        Assert.Equal(0x00, packed[639]);
    }

    [Fact]
    public void Invert_FlipsAllBits()
    {
        var canvas = new PixelCanvas(128, 40);
        canvas.SetPixel(0, 0, true);
        canvas.Invert();

        byte[] packed = canvas.ToGameSenseBytes();
        Assert.Equal(0x7F, packed[0]);
        Assert.Equal(0xFF, packed[1]);
    }

    [Fact]
    public void PixelShift_OffsetsDrawnPixelsSafely()
    {
        var canvas = new PixelCanvas(128, 40) { OffsetX = 1, OffsetY = 1 };
        canvas.SetPixel(0, 0, true);
        canvas.SetPixel(127, 39, true); // Out of bounds after +1,+1 => safely clipped

        Assert.False(canvas.GetPixelRaw(0, 0));
        Assert.True(canvas.GetPixelRaw(1, 1));
    }

    [Theory]
    [InlineData(SparklineStyle.Line)]
    [InlineData(SparklineStyle.FilledArea)]
    public void DrawSparkline_SpansFullWidthOfGraphBox(SparklineStyle style)
    {
        var canvas = new PixelCanvas(128, 40);
        double[] samples = [20, 40, 60, 50, 80, 70, 90, 55, 65, 75];

        canvas.DrawSparkline(1, 10, 126, 29, samples, style, fixedMax: 100);

        // Verify pixels are drawn in both the left half (x=5..30) and right half (x=95..122) inside the border
        bool hasLeftHalfPixels = false;
        bool hasRightHalfPixels = false;
        for (int y = 12; y <= 37; y++)
        {
            for (int x = 5; x <= 30; x++)
                if (canvas.GetPixelRaw(x, y)) hasLeftHalfPixels = true;
            for (int x = 95; x <= 122; x++)
                if (canvas.GetPixelRaw(x, y)) hasRightHalfPixels = true;
        }

        Assert.True(hasLeftHalfPixels, $"Expected {style} sparkline to occupy left half of graph area.");
        Assert.True(hasRightHalfPixels, $"Expected {style} sparkline to occupy right half of graph area.");
    }
}
