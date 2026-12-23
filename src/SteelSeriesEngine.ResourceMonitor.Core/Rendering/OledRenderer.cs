using System.Text.RegularExpressions;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Rendering;

public sealed class OledRenderer
{
    public PixelCanvas RenderScreen(
        ScreenConfig screen,
        HardwareSnapshot snapshot,
        MetricHistoryStore history,
        AppConfig config,
        OledDeviceSpec deviceSpec,
        AlertStatus alert,
        bool alertFlashPhase,
        int pixelShiftX = 0,
        int pixelShiftY = 0)
    {
        var canvas = new PixelCanvas(deviceSpec.Width, deviceSpec.Height)
        {
            OffsetX = pixelShiftX,
            OffsetY = pixelShiftY
        };

        if (alert.IsActive && config.TemperatureAlert.OverrideActiveScreen)
        {
            RenderAlertScreen(canvas, alert, config.TemperatureUnit);
            if (config.TemperatureAlert.FlashInvert && alertFlashPhase)
                canvas.Invert();
            return canvas;
        }

        switch (screen.Layout)
        {
            case LayoutTemplate.TwoLines:
                RenderTwoLines(canvas, screen, snapshot, config);
                break;
            case LayoutTemplate.ThreeLines:
                RenderThreeLines(canvas, screen, snapshot, config);
                break;
            case LayoutTemplate.Grid2x2:
                RenderGrid2x2(canvas, screen, snapshot, config);
                break;
            case LayoutTemplate.ProgressBars:
                RenderProgressBars(canvas, screen, snapshot, config);
                break;
            case LayoutTemplate.Sparkline:
                RenderSparkline(canvas, screen, snapshot, history, config);
                break;
            case LayoutTemplate.HeroSingle:
                RenderHeroSingle(canvas, screen, snapshot, config);
                break;
            default:
                RenderTwoLines(canvas, screen, snapshot, config);
                break;
        }

        // Small alert indicator badge in top-right if alert active without full screen override
        if (alert.IsActive && !config.TemperatureAlert.OverrideActiveScreen)
        {
            canvas.FillRect(canvas.Width - 9, 0, 9, 9, false);
            PixelIcons.Draw(canvas, canvas.Width - 8, 1, PixelIconType.Alert);
        }

        bool shouldInvert = screen.InvertColors || (alert.IsActive && config.TemperatureAlert.FlashInvert && alertFlashPhase);
        if (shouldInvert)
            canvas.Invert();

        return canvas;
    }

    public (string Line1, string Line2) RenderTextFallback(
        ScreenConfig screen,
        HardwareSnapshot snapshot,
        AppConfig config,
        AlertStatus alert)
    {
        if (alert.IsActive && config.TemperatureAlert.OverrideActiveScreen)
            return (alert.Title, alert.Detail);

        string FormatSlotLine(int index)
        {
            if (index >= screen.Slots.Count) return string.Empty;
            var slot = screen.Slots[index];
            if (slot.PrimaryMetric == MetricType.None) return string.Empty;

            var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
            string label = slot.EffectiveLabel;
            string part = string.IsNullOrEmpty(label) ? primary.Text : $"{label}: {primary.Text}";

            if (slot.SecondaryMetric != MetricType.None)
            {
                var secondary = MetricFormatter.Resolve(snapshot, slot.SecondaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
                part += $" {secondary.Text}";
            }
            return part;
        }

        return (FormatSlotLine(0), FormatSlotLine(1));
    }

    /// <summary>Approximates how SteelSeries GG draws the two text lines, so the preview matches text mode.</summary>
    public PixelCanvas RenderTextPreview(OledDeviceSpec deviceSpec, string line1, string line2)
    {
        var canvas = new PixelCanvas(deviceSpec.Width, deviceSpec.Height);
        int x = Math.Clamp(canvas.Width - 2 - PixelFont5x7.MeasureWidth(line1.Length > line2.Length ? line1 : line2), 2, 20);
        PixelFont5x7.DrawText(canvas, x, canvas.Height / 2 - 9, line1);
        PixelFont5x7.DrawText(canvas, x, canvas.Height / 2 + 2, line2);
        return canvas;
    }

    public static string FormatAlertDetail(AlertStatus alert, TemperatureUnit unit)
    {
        if (unit == TemperatureUnit.Fahrenheit)
        {
            double tempF = alert.CurrentTempC * 9.0 / 5.0 + 32.0;
            double thrF = alert.ThresholdC * 9.0 / 5.0 + 32.0;
            return $"{tempF:0}°F (>{thrF:0}°F)";
        }

        // Only the unit after a number gets a degree sign, not the "C" in "CPU".
        return Regex.Replace(alert.Detail, @"(?<=\d)C", "°C");
    }

    private static void RenderAlertScreen(PixelCanvas canvas, AlertStatus alert, TemperatureUnit unit)
    {
        canvas.DrawRect(0, 0, canvas.Width, canvas.Height, true);
        canvas.DrawRect(1, 1, canvas.Width - 2, canvas.Height - 2, true);

        // Header bar with alert icons
        PixelIcons.Draw(canvas, 6, 5, PixelIconType.Alert);
        PixelIcons.Draw(canvas, canvas.Width - 13, 5, PixelIconType.Alert);
        PixelFont5x7.DrawTextCentered(canvas, canvas.Width / 2, 5, alert.Title);

        canvas.DrawHLine(4, 15, canvas.Width - 8, true);

        string detail = FormatAlertDetail(alert, unit);
        int detailScale = PixelFont5x7.MeasureWidth(detail, 2) <= canvas.Width - 10 ? 2 : 1;
        int detailY = detailScale == 2 ? 19 : 23;
        PixelFont5x7.DrawTextCentered(canvas, canvas.Width / 2, detailY, detail, detailScale);
    }

    private static void RenderTwoLines(PixelCanvas canvas, ScreenConfig screen, HardwareSnapshot snapshot, AppConfig config)
    {
        int rowHeight = canvas.Height / 2;

        for (int i = 0; i < 2; i++)
        {
            if (i >= screen.Slots.Count) break;
            var slot = screen.Slots[i];
            if (slot.PrimaryMetric == MetricType.None) continue;

            int top = i * rowHeight;
            bool drawBar = slot.ShowProgressBar;
            int textY = drawBar ? top + 2 : top + (rowHeight - PixelFont5x7.GlyphHeight) / 2;

            var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
            int x = 2;

            if (screen.ShowIcons && slot.ShowIcon)
            {
                var icon = MetricCatalog.GetIcon(slot.PrimaryMetric);
                if (icon != PixelIconType.None)
                {
                    PixelIcons.Draw(canvas, x, textY, icon);
                    x += PixelIcons.IconSize + 3;
                }
            }

            string label = slot.EffectiveLabel;
            if (!string.IsNullOrEmpty(label))
            {
                PixelFont5x7.DrawText(canvas, x, textY, label);
                x += PixelFont5x7.MeasureWidth(label) + 4;
            }

            if (slot.SecondaryMetric != MetricType.None)
            {
                var secondary = MetricFormatter.Resolve(snapshot, slot.SecondaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
                PixelFont5x7.DrawText(canvas, x, textY, primary.Text);
                PixelFont5x7.DrawTextRightAligned(canvas, canvas.Width - 2, textY, secondary.Text);
            }
            else
            {
                PixelFont5x7.DrawTextRightAligned(canvas, canvas.Width - 2, textY, primary.Text);
            }

            if (drawBar && primary.ProgressPercent.HasValue)
            {
                int barY = top + rowHeight - 7;
                canvas.DrawProgressBar(2, barY, canvas.Width - 4, 5, primary.ProgressPercent.Value);
            }
        }

        if (screen.ShowDividers)
            canvas.DrawDottedHLine(2, rowHeight, canvas.Width - 4, true);
    }

    private static void RenderThreeLines(PixelCanvas canvas, ScreenConfig screen, HardwareSnapshot snapshot, AppConfig config)
    {
        int rowHeight = canvas.Height / 3;
        int topPadding = Math.Max(0, (canvas.Height - rowHeight * 3) / 2);

        for (int i = 0; i < 3; i++)
        {
            if (i >= screen.Slots.Count) break;
            var slot = screen.Slots[i];
            if (slot.PrimaryMetric == MetricType.None) continue;

            int top = topPadding + i * rowHeight;
            int textY = top + Math.Max(1, (rowHeight - PixelFont5x7.GlyphHeight) / 2);

            var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces, compact: true);
            int x = 2;

            if (screen.ShowIcons && slot.ShowIcon)
            {
                var icon = MetricCatalog.GetIcon(slot.PrimaryMetric);
                if (icon != PixelIconType.None)
                {
                    PixelIcons.Draw(canvas, x, textY, icon);
                    x += PixelIcons.IconSize + 3;
                }
            }

            string label = slot.EffectiveLabel;
            if (!string.IsNullOrEmpty(label))
            {
                PixelFont5x7.DrawText(canvas, x, textY, label);
                x += PixelFont5x7.MeasureWidth(label) + 4;
            }

            if (slot.SecondaryMetric != MetricType.None)
            {
                var secondary = MetricFormatter.Resolve(snapshot, slot.SecondaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces, compact: true);
                PixelFont5x7.DrawText(canvas, x, textY, primary.Text);
                PixelFont5x7.DrawTextRightAligned(canvas, canvas.Width - 2, textY, secondary.Text);
            }
            else
            {
                PixelFont5x7.DrawTextRightAligned(canvas, canvas.Width - 2, textY, primary.Text);
            }

            if (screen.ShowDividers && i < 2)
                canvas.DrawDottedHLine(2, top + rowHeight, canvas.Width - 4, true);
        }
    }

    private static void RenderGrid2x2(PixelCanvas canvas, ScreenConfig screen, HardwareSnapshot snapshot, AppConfig config)
    {
        int halfW = canvas.Width / 2;
        int halfH = canvas.Height / 2;

        if (screen.ShowDividers)
        {
            canvas.DrawVLine(halfW, 1, canvas.Height - 2, true);
            canvas.DrawHLine(1, halfH, canvas.Width - 2, true);
        }

        for (int i = 0; i < 4; i++)
        {
            if (i >= screen.Slots.Count) break;
            var slot = screen.Slots[i];
            if (slot.PrimaryMetric == MetricType.None) continue;

            int col = i % 2;
            int row = i / 2;
            int cellX = col == 0 ? 1 : halfW + 2;
            int cellW = col == 0 ? halfW - 2 : canvas.Width - halfW - 3;
            int cellY = row == 0 ? 1 : halfH + 2;
            int cellH = row == 0 ? halfH - 2 : canvas.Height - halfH - 3;

            var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces, compact: true);
            string label = slot.EffectiveLabel;

            int textY = cellY + (cellH - PixelFont5x7.GlyphHeight) / 2;
            int x = cellX + 1;

            if (!string.IsNullOrEmpty(label))
            {
                string shortLbl = label.Length > 3 ? label[..3] : label;
                PixelFont5x7.DrawText(canvas, x, textY, shortLbl);
            }

            PixelFont5x7.DrawTextRightAligned(canvas, cellX + cellW - 1, textY, primary.Text);
        }
    }

    private static void RenderProgressBars(PixelCanvas canvas, ScreenConfig screen, HardwareSnapshot snapshot, AppConfig config)
    {
        var activeSlots = screen.Slots.Take(3).Where(s => s.PrimaryMetric != MetricType.None).ToList();
        if (activeSlots.Count == 0) return;

        int rowHeight = canvas.Height / activeSlots.Count;
        int topPadding = Math.Max(0, (canvas.Height - rowHeight * activeSlots.Count) / 2);

        for (int i = 0; i < activeSlots.Count; i++)
        {
            var slot = activeSlots[i];
            int top = topPadding + i * rowHeight;
            int textY = top + Math.Max(1, (rowHeight - PixelFont5x7.GlyphHeight) / 2);

            var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces, compact: true);
            string label = slot.EffectiveLabel;
            if (label.Length > 4) label = label[..4];

            int x = 2;
            if (screen.ShowIcons && slot.ShowIcon)
            {
                var icon = MetricCatalog.GetIcon(slot.PrimaryMetric);
                if (icon != PixelIconType.None)
                {
                    PixelIcons.Draw(canvas, x, textY, icon);
                    x += PixelIcons.IconSize + 2;
                }
            }

            if (!string.IsNullOrEmpty(label))
            {
                PixelFont5x7.DrawText(canvas, x, textY, label);
                x += 24;
            }

            int valueWidth = Math.Max(26, PixelFont5x7.MeasureWidth(primary.Text) + 3);
            int barWidth = Math.Max(16, canvas.Width - x - valueWidth - 2);
            int barHeight = Math.Clamp(rowHeight - 4, 5, 8);
            int barY = top + (rowHeight - barHeight) / 2;

            canvas.DrawProgressBar(x, barY, barWidth, barHeight, primary.ProgressPercent ?? 0);
            PixelFont5x7.DrawTextRightAligned(canvas, canvas.Width - 2, textY, primary.Text);
        }
    }

    private static void RenderSparkline(
        PixelCanvas canvas,
        ScreenConfig screen,
        HardwareSnapshot snapshot,
        MetricHistoryStore history,
        AppConfig config)
    {
        if (screen.Slots.Count == 0) return;
        var slot = screen.Slots[0];
        if (slot.PrimaryMetric == MetricType.None) return;

        var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
        int x = 2;
        int headerY = 1;

        if (screen.ShowIcons && slot.ShowIcon)
        {
            var icon = MetricCatalog.GetIcon(slot.PrimaryMetric);
            if (icon != PixelIconType.None)
            {
                PixelIcons.Draw(canvas, x, headerY, icon);
                x += PixelIcons.IconSize + 3;
            }
        }

        string label = slot.EffectiveLabel;
        if (!string.IsNullOrEmpty(label))
        {
            PixelFont5x7.DrawText(canvas, x, headerY, label);
            x += PixelFont5x7.MeasureWidth(label) + 4;
        }

        PixelFont5x7.DrawText(canvas, x, headerY, primary.Text);

        if (slot.SecondaryMetric != MetricType.None)
        {
            var secondary = MetricFormatter.Resolve(snapshot, slot.SecondaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
            PixelFont5x7.DrawTextRightAligned(canvas, canvas.Width - 2, headerY, secondary.Text);
        }

        string historyKey = MetricFormatter.GetHistoryKey(slot.PrimaryMetric, slot.CustomSensorId);
        double[] samples = history.GetSamples(historyKey);

        double? fixedMax = slot.PrimaryMetric is MetricType.CpuLoad
            or MetricType.GpuLoad
            or MetricType.GpuVramPercent
            or MetricType.GpuFanPercent
            or MetricType.RamPercent
            or MetricType.StorageActivity
            or MetricType.StorageFreePercent
            or MetricType.BatteryPercent
            ? 100.0
            : null;

        int graphY = 10;
        int graphH = canvas.Height - graphY - 1;
        canvas.DrawSparkline(1, graphY, canvas.Width - 2, graphH, samples, slot.SparklineStyle, fixedMax);
    }

    private static void RenderHeroSingle(PixelCanvas canvas, ScreenConfig screen, HardwareSnapshot snapshot, AppConfig config)
    {
        if (screen.Slots.Count == 0) return;
        var slot = screen.Slots[0];
        if (slot.PrimaryMetric == MetricType.None) return;

        var primary = MetricFormatter.Resolve(snapshot, slot.PrimaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
        bool hasSecondary = slot.SecondaryMetric != MetricType.None;
        bool hasLabel = !string.IsNullOrEmpty(slot.EffectiveLabel);
        bool hasBar = slot.ShowProgressBar && primary.ProgressPercent.HasValue;

        // Fit scale=2 if text fits comfortably
        int mainScale = PixelFont5x7.MeasureWidth(primary.Text, 2) <= canvas.Width - 6 ? 2 : 1;
        int mainHeight = PixelFont5x7.GlyphHeight * mainScale;

        bool hasFooter = hasSecondary || hasBar || hasLabel;
        int mainY = hasFooter ? 4 : (canvas.Height - mainHeight) / 2;

        PixelFont5x7.DrawTextCentered(canvas, canvas.Width / 2, mainY, primary.Text, mainScale);

        if (screen.ShowDividers && hasFooter)
            canvas.DrawDottedHLine(8, mainY + mainHeight + 3, canvas.Width - 16, true);

        int footerY = canvas.Height - 9;

        if (hasBar)
        {
            if (hasLabel)
            {
                PixelFont5x7.DrawText(canvas, 3, footerY, slot.EffectiveLabel);
                int barX = PixelFont5x7.MeasureWidth(slot.EffectiveLabel) + 7;
                canvas.DrawProgressBar(barX, footerY + 1, canvas.Width - barX - 3, 5, primary.ProgressPercent!.Value);
            }
            else
            {
                canvas.DrawProgressBar(6, footerY + 1, canvas.Width - 12, 5, primary.ProgressPercent!.Value);
            }
        }
        else if (hasSecondary)
        {
            var secondary = MetricFormatter.Resolve(snapshot, slot.SecondaryMetric, config, slot.CustomSensorId, slot.DecimalPlaces);
            string footerText = hasLabel ? $"{slot.EffectiveLabel}  {secondary.Text}" : secondary.Text;
            PixelFont5x7.DrawTextCentered(canvas, canvas.Width / 2, footerY, footerText);
        }
        else if (hasLabel)
        {
            PixelFont5x7.DrawTextCentered(canvas, canvas.Width / 2, footerY, slot.EffectiveLabel);
        }
    }
}
