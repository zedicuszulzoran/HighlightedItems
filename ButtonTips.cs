using System;
using System.Drawing;
using System.Linq;
using HighlightedItems.Utils;
using TextSizing;
using RectangleF = ExileCore2.Shared.RectangleF;
using Vector2 = System.Numerics.Vector2;

namespace HighlightedItems;

public partial class HighlightedItems
{
    private static readonly Color TipBack = Color.FromArgb(240, 23, 26, 31), TipText = Color.FromArgb(255, 225, 228, 235);

    // First line is the title, in the button's own colour
    private void ButtonTip(RectangleF button, Color color, params string[] lines)
    {
        if (!Settings.ShowButtonTips || !button.Contains(Mouse.GetCursorPosition() - WindowOffset)) return;
        const float pad = 10f, gap = 8f;
        using var _ = TextSize.Use(Graphics, Settings.TextSizes.ButtonTips);
        var sizes = lines.Select(l => Graphics.MeasureText(l)).ToList();
        float line = sizes.Max(s => s.Y) + 2, width = sizes.Max(s => s.X) + pad * 2, height = line * lines.Length + pad * 2;

        // Above the button, or below it when there's no room
        var window = GameController.Window.GetWindowRectangleTimeCache;
        float x = Math.Clamp(button.Center.X - width / 2, 0f, Math.Max(0f, window.Width - width));
        float y = button.Top - height - gap >= 0 ? button.Top - height - gap : button.Bottom + gap;
        var box = new RectangleF(x, y, width, height);
        Graphics.DrawBox(box, TipBack);
        Graphics.DrawFrame(box.TopLeft, box.BottomRight, color, 2);
        for (int i = 0; i < lines.Length; i++)
            Graphics.DrawText(lines[i], new Vector2(x + pad, y + pad + i * line), i == 0 ? color : TipText);
    }
}
