using MindMesh.Core.Models;

namespace MindMesh.Core.Physics;

/// <summary>
/// 2D orthographic camera managing pan and zoom transforms between world space and screen space.
/// </summary>
public sealed class CameraTransform
{
    public const double MinZoom = 0.25;
    public const double MaxZoom = 3.5;

    public double CenterX { get; set; }

    public double CenterY { get; set; }

    public double Zoom { get; set; } = 1.0;

    public (double X, double Y) WorldToScreen(
        double worldX,
        double worldY,
        double viewportWidth,
        double viewportHeight)
    {
        var sx = (viewportWidth * 0.5) + ((worldX - CenterX) * Zoom);
        var sy = (viewportHeight * 0.5) + ((worldY - CenterY) * Zoom);
        return (sx, sy);
    }

    public (double X, double Y) ScreenToWorld(
        double screenX,
        double screenY,
        double viewportWidth,
        double viewportHeight)
    {
        var safeZoom = Math.Max(Zoom, 0.0001);
        var wx = CenterX + ((screenX - (viewportWidth * 0.5)) / safeZoom);
        var wy = CenterY + ((screenY - (viewportHeight * 0.5)) / safeZoom);
        return (wx, wy);
    }

    public void PanByScreenDelta(double deltaScreenX, double deltaScreenY)
    {
        var safeZoom = Math.Max(Zoom, 0.0001);
        CenterX -= deltaScreenX / safeZoom;
        CenterY -= deltaScreenY / safeZoom;
    }

    public void ZoomAt(
        double screenX,
        double screenY,
        double zoomFactor,
        double viewportWidth,
        double viewportHeight)
    {
        if (zoomFactor <= 0 || double.IsNaN(zoomFactor) || double.IsInfinity(zoomFactor))
        {
            return;
        }

        var (beforeX, beforeY) = ScreenToWorld(screenX, screenY, viewportWidth, viewportHeight);
        Zoom = Math.Clamp(Zoom * zoomFactor, MinZoom, MaxZoom);
        var (afterX, afterY) = ScreenToWorld(screenX, screenY, viewportWidth, viewportHeight);

        CenterX += beforeX - afterX;
        CenterY += beforeY - afterY;
    }

    public void Reset()
    {
        CenterX = 0.0;
        CenterY = 0.0;
        Zoom = 1.0;
    }

    public void FitToNodes(
        IReadOnlyList<NoteNode> notes,
        double viewportWidth,
        double viewportHeight,
        double padding = 95.0)
    {
        if (notes.Count == 0 || viewportWidth <= 10 || viewportHeight <= 10)
        {
            Reset();
            return;
        }

        var minX = notes.Min(n => n.X);
        var maxX = notes.Max(n => n.X);
        var minY = notes.Min(n => n.Y);
        var maxY = notes.Max(n => n.Y);

        CenterX = (minX + maxX) * 0.5;
        CenterY = (minY + maxY) * 0.5;

        var spanX = Math.Max(120.0, maxX - minX);
        var spanY = Math.Max(120.0, maxY - minY);

        var usableWidth = Math.Max(80.0, viewportWidth - (padding * 2));
        var usableHeight = Math.Max(80.0, viewportHeight - (padding * 2));

        var fitZoom = Math.Min(usableWidth / spanX, usableHeight / spanY);
        Zoom = Math.Clamp(fitZoom, MinZoom, 1.35);
    }
}
