using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Viewer;

public static class Brand
{
    public const string Client = "Frontier Client", World = "Kenshi: Kathun Frontier";
#if FRONTIER_1401
    internal const int Build=1401;
#else
    internal const int Build=1400;
#endif
    public static string Edition => "0.7  /  "+Ticket.Label(Build);
    public const string Name = Client + "   —   " + World;
    public const string Subtitle = "Фанатская сборка Kenshi в мире Star Wars";
    public const string Author = "Сборка и клиент от Dantos50", Channel = "https://www.youtube.com/@dantos50";
}

// Two cut corners, one device-independent stroke. Keeps the control's layout and hit area.
public sealed class Plate : Border
{
    public double Cut { get; set; } = 9;
    protected override void OnRender(DrawingContext dc)
    {
        double stroke = BorderThickness.Left, p = stroke * .5;
        double w = ActualWidth - p, h = ActualHeight - p;
        if (w <= p || h <= p) return;
        var cut = Math.Min(Cut, Math.Min(w - p, h - p) / 2);
        var outline = new StreamGeometry();
        using (var ctx = outline.Open())
        {
            ctx.BeginFigure(new Point(p,p), true, true);
            ctx.PolyLineTo([new(w-cut,p),new(w,p+cut),new(w,h),new(p+cut,h),new(p,h-cut)],true,false);
        }
        outline.Freeze();
        dc.DrawGeometry(Background, stroke == 0 ? null : new Pen(BorderBrush, stroke), outline);
    }
}
