using System.Windows;
using System.Windows.Media;

namespace KarimEldamatyWindows;

public sealed partial class BoardCanvas
{
    private readonly DrawingVisual draftingOverlay = new();
    private enum GuideHandle { None, Move, Rotate, Resize }
    private readonly record struct GuideEdge(Point Start, Point End)
    {
        public Point Project(Point point)
        {
            var direction = End - Start;
            double offset = Vector.Multiply(point - Start, direction) / Math.Max(.000001, direction.LengthSquared);
            return Start + direction * Math.Clamp(offset, 0, 1);
        }
    }

    private static readonly InkColor GuideTint = new(.40, .34, .91);
    private static readonly Pen GuideOutline = BoardRenderer.MakePen(GuideTint, 1.05, "Solid");
    private static readonly Pen GuideRule = BoardRenderer.MakePen(new InkColor(.40, .34, .91, .56), .85, "Solid");
    private static readonly Brush GuideFill = GuideTint.Brush(.055);
    private string? activeGuide;
    private Point? guideCenter;
    private GuideHandle guideHandle;
    private Point guideDragOrigin;
    private GuideEdge? lockedGuideEdge;

    internal double GuideAngle { get; set; }
    internal double GuideSize { get; set; } = 100;
    internal bool GuideEdgeOnly { get; set; }
    internal bool GuideSnapping { get; set; } = true;
    internal bool GuideDragging => guideHandle != GuideHandle.None;
    internal event Action? GuideMoved;

    internal void ShowDraftingGuide(string? name)
    {
        if (activeGuide != name) FinishStroke();
        activeGuide = name;
        DrawDraftingGuide();
    }

    internal void ResetGuidePlacement()
    {
        guideCenter = null;
        DrawDraftingGuide();
    }

    internal void DrawDraftingGuide()
    {
        using var dc = draftingOverlay.RenderOpen();
        if (ActualWidth <= 0 || ActualHeight <= 0 || activeGuide == null) return;
        var center = ScreenPoint(GuideWorldCenter());
        var axis = GuideDirection();
        var normal = new Vector(-axis.Y, axis.X);
        double length = GuideScreenLength;
        var edges = GuideEdges(center, axis, normal, length);
        if (!GuideEdgeOnly && activeGuide == "360° protractor")
        {
            double radius = length / 2;
            dc.DrawEllipse(GuideFill, GuideOutline, center, radius, radius);
            dc.DrawLine(GuideRule, center - normal * radius, center + normal * radius);
            int step = radius < 52 ? 15 : 5;
            for (int degrees = 0; degrees < 360; degrees += step)
            {
                double radians = (degrees + GuideAngle) * Math.PI / 180;
                var ray = new Vector(Math.Cos(radians), -Math.Sin(radians));
                bool major = degrees % 30 == 0;
                dc.DrawLine(GuideRule, center + ray * (radius - (major ? 9 : 5)), center + ray * radius);
                if (major && radius >= 56)
                    BoardRenderer.DrawText(dc, degrees.ToString(), center + ray * (radius - 21) - new Vector(8, 6), 9, GuideTint);
            }
        }
        else if (!GuideEdgeOnly && edges.Length > 1)
        {
            var outline = new StreamGeometry();
            using (var path = outline.Open())
            {
                path.BeginFigure(edges[0].Start, true, true);
                path.PolyLineTo(edges.Select(edge => edge.End).ToArray(), true, true);
            }
            dc.DrawGeometry(GuideFill, GuideOutline, outline);
        }
        var edge = edges[0];
        dc.DrawLine(GuideOutline, edge.Start, edge.End);
        if (activeGuide is "Ruler" or "Angle ruler" || GuideEdgeOnly)
        {
            double step = GuideSize <= 120 ? 5 : 10;
            while (step * length / GuideSize < 8) step *= 2;
            for (double mm = 0; mm <= GuideSize; mm += step)
            {
                var at = edge.Start + axis * (length * mm / GuideSize);
                var tick = mm % (step * 5) == 0;
                dc.DrawLine(GuideRule, at, at + normal * (tick ? 10 : 6));
                if (tick && mm < GuideSize) BoardRenderer.DrawText(dc, BoardRenderer.Formatted(mm), at + normal * 13, 9, GuideTint);
            }
        }
        DrawGuideHandle(dc, center, "↕");
        DrawGuideHandle(dc, center + axis * (length / 2 + 27), "↻");
        DrawGuideHandle(dc, center + axis * (length / 2), "↔");
    }

    private static void DrawGuideHandle(DrawingContext dc, Point point, string label)
    {
        dc.DrawEllipse(Brushes.White, GuideOutline, point, 7, 7);
        BoardRenderer.DrawText(dc, label, point - new Vector(4, 7), 10, GuideTint);
    }

    private double GuideScreenLength => Math.Max(1, session.Board.DrawingPoints(GuideSize) * session.Zoom);
    private Point GuideWorldCenter() => guideCenter ??= WorldPoint(new(ActualWidth * .67, ActualHeight * .45));
    private Vector GuideDirection()
    {
        var angle = GuideAngle * Math.PI / 180;
        return new Vector(Math.Cos(angle), -Math.Sin(angle));
    }

    private GuideEdge[] GuideEdges(Point center, Vector axis, Vector normal, double length)
    {
        var right = center + axis * (length / 2);
        var left = center - axis * (length / 2);
        if (GuideEdgeOnly || activeGuide is "Angle ruler" or "360° protractor")
            return [new(left, right)];
        if (activeGuide == "Ruler")
        {
            var depth = normal * Math.Min(48, length * .15);
            return [new(left, right), new(right, right + depth), new(right + depth, left + depth), new(left + depth, left)];
        }
        var top = left - normal * length * (activeGuide == "45° triangle" ? 1 : Math.Tan(Math.PI / 6));
        return [new(left, right), new(right, top), new(top, left)];
    }

    private GuideEdge? GuideAt(Point world)
    {
        if (activeGuide == null || !GuideSnapping) return null;
        var axis = GuideDirection();
        var point = ScreenPoint(world);
        var edges = GuideEdges(ScreenPoint(GuideWorldCenter()), axis, new(-axis.Y, axis.X), GuideScreenLength);
        var threshold = 10d;
        GuideEdge? match = null;
        foreach (var edge in edges)
        {
            var distance = (point - edge.Project(point)).Length;
            if (distance > threshold) continue;
            threshold = distance;
            match = new GuideEdge(WorldPoint(edge.Start), WorldPoint(edge.End));
        }
        return match;
    }

    private Point GuidedPoint(Point point) => lockedGuideEdge is { } edge ? OnPage(edge.Project(point)) : point;

    private bool TryDragGuide(Point pointer)
    {
        if (activeGuide == null) return false;
        var center = ScreenPoint(GuideWorldCenter());
        var axis = GuideDirection();
        double radius = GuideScreenLength * .5;
        guideHandle = (pointer - center).Length <= 9 ? GuideHandle.Move :
            (pointer - center - axis * (radius + 27)).Length <= 9 ? GuideHandle.Rotate :
            (pointer - center - axis * radius).Length <= 9 ? GuideHandle.Resize : GuideHandle.None;
        guideDragOrigin = pointer - (Vector)center;
        return GuideDragging;
    }

    private void DragGuide(Point pointer)
    {
        var vector = pointer - ScreenPoint(GuideWorldCenter());
        switch (guideHandle)
        {
            case GuideHandle.Move:
                guideCenter = WorldPoint(pointer - (Vector)guideDragOrigin);
                break;
            case GuideHandle.Rotate:
                GuideAngle = WrapGuideAngle(Math.Atan2(-vector.Y, vector.X) * 180 / Math.PI);
                break;
            case GuideHandle.Resize:
                double millimetres = session.Board.Millimetres(2 * Math.Abs(Vector.Multiply(vector, GuideDirection())) / session.Zoom);
                GuideSize = Math.Clamp(Math.Round(millimetres, 1), 1, 10000);
                break;
        }
        DrawDraftingGuide();
        GuideMoved?.Invoke();
    }

    internal static double WrapGuideAngle(double degrees) => (degrees % 360 + 360) % 360;
}
