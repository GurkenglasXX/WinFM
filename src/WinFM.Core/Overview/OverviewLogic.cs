using WinFM.Core.Windows;

namespace WinFM.Core.Overview;

public static class WindowQuery
{
    public static bool Matches(WindowInfo window, string query)
    {
        foreach (var token in query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!window.Title.Contains(token, StringComparison.OrdinalIgnoreCase)
                && !window.ProcessName.Contains(token, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }
}

public static class GridLayout
{
    public static int Columns(int count, double width, double height, double tileAspect)
    {
        if (count <= 1) return 1;
        int best = 1;
        double bestTileWidth = 0;
        for (int cols = 1; cols <= count; cols++)
        {
            int rows = (count + cols - 1) / cols;
            double tileWidth = Math.Min(width / cols, height / rows * tileAspect);
            if (tileWidth > bestTileWidth)
            {
                bestTileWidth = tileWidth;
                best = cols;
            }
        }
        return best;
    }
}

public enum NavDirection { Left, Right, Up, Down }

public static class GridNavigation
{
    public static int Move(int index, NavDirection direction, int count, int columns)
    {
        if (count <= 0) return -1;
        index = Math.Clamp(index, 0, count - 1);
        int lastRow = (count - 1) / columns;
        return direction switch
        {
            NavDirection.Left => Math.Max(0, index - 1),
            NavDirection.Right => Math.Min(count - 1, index + 1),
            NavDirection.Up => index - columns >= 0 ? index - columns : index,
            NavDirection.Down => index + columns < count ? index + columns
                : index / columns < lastRow ? count - 1 : index,
            _ => index,
        };
    }
}
