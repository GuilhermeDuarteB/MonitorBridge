
using System.Windows;
using WpfPoint = System.Windows.Point;

namespace MonitorBridge.App.Helpers;

public static class CoordinateMapper
{
    public static bool TryMapToMonitor(
        WpfPoint pointer,
        double controlWidth,
        double controlHeight,
        int monitorWidth,
        int monitorHeight,
        out WpfPoint mappedPosition,
        out Rect displayedImageBounds)
    {
        mappedPosition = new WpfPoint(0, 0);
        displayedImageBounds = Rect.Empty;

        if (controlWidth <= 0 ||
            controlHeight <= 0 ||
            monitorWidth <= 0 ||
            monitorHeight <= 0)
        {
            return false;
        }

        double scale = Math.Min(
            controlWidth / monitorWidth,
            controlHeight / monitorHeight
        );

        double displayedWidth = monitorWidth * scale;
        double displayedHeight = monitorHeight * scale;

        double offsetX = (controlWidth - displayedWidth) / 2;
        double offsetY = (controlHeight - displayedHeight) / 2;

        displayedImageBounds = new Rect(
            offsetX,
            offsetY,
            displayedWidth,
            displayedHeight
        );

        if (!displayedImageBounds.Contains(pointer))
            return false;

        double relativeX =
            (pointer.X - offsetX) / displayedWidth;

        double relativeY =
            (pointer.Y - offsetY) / displayedHeight;

        int x = (int)Math.Round(relativeX * (monitorWidth - 1));
        int y = (int)Math.Round(relativeY * (monitorHeight - 1));

        mappedPosition = new WpfPoint(
            Math.Clamp(x, 0, monitorWidth - 1),
            Math.Clamp(y, 0, monitorHeight - 1)
        );

        return true;
    }
}
