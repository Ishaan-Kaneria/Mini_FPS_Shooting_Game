using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the minimap and the city map's parts go (lane D, M2), as plain arithmetic so the headless check can try every screen. All
/// rects are in canvas units of a Kesar canvas (<see cref="KesarUI.Canvas"/>: 1920 x 1080 reference, width and height matched half
/// and half), origin at the bottom left. A handset gets its own layout in millimetres of glass (Docs/rules/UI.md: never a scaled
/// desktop): a smaller minimap clear of the pause button, and the city map's controls in two columns of touch-sized buttons.
/// </summary>
public static class KesarMapLayout
{
    public enum Control { ZoomOut, ZoomIn, Centre, Waypoint, MinimapTurn, FullTurn, Close }

    public struct Mini { public Rect frame, line; }
    public struct Full { public Rect heading, viewport, panel, info, legend; public List<(Control id, Rect r)> controls; public float buttonH; }

    /// <summary>Canvas units per screen pixel's inverse: what a CanvasScaler at 1920 x 1080, match 0.5, scales by.</summary>
    public static float CanvasScale(Vector2 screen) => Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(screen.x / 1920f, 2f), Mathf.Log(screen.y / 1080f, 2f), 0.5f));
    public static Vector2 CanvasSize(Vector2 screen) => screen / CanvasScale(screen);
    /// <summary>Millimetres of glass in canvas units.</summary>
    public static float Mm(float mm, float dpi, float canvasScale) => mm * dpi / 25.4f / Mathf.Max(1e-3f, canvasScale);

    /// <summary>The minimap: top right. Desktop: a share of the height. Handset: millimetres, below the pause button's corner.</summary>
    public static Mini Minimap(Vector2 canvas, float canvasScale, float dpi, bool handset, KesarMapData.Minimap c)
    {
        float side, margin, top;
        if (handset) { side = Mm(c.handset_mm, dpi, canvasScale); margin = Mm(c.margin_mm, dpi, canvasScale); top = margin + Mm(c.handset_top_reserve_mm, dpi, canvasScale); }
        else { side = canvas.y * c.desktop_height_share; margin = c.margin_px; top = margin; }
        side = Mathf.Min(side, canvas.y * 0.45f, canvas.x * 0.3f);
        var frame = new Rect(canvas.x - margin - side, canvas.y - top - side, side, side);
        float lh = handset ? Mm(4.5f, dpi, canvasScale) : 30f;
        return new Mini { frame = frame, line = new Rect(frame.x - side * 0.5f, frame.y - lh - 4f, side * 1.5f, lh) };
    }

    /// <summary>The city map: a heading, the map itself, and a panel of controls (one column on a desktop, two on a handset).</summary>
    public static Full City(Vector2 canvas, float canvasScale, float dpi, bool handset, KesarMapData.Full c)
    {
        var f = new Full { controls = new List<(Control, Rect)>() };
        float m = handset ? Mm(3f, dpi, canvasScale) : 40f, gap = handset ? Mm(2f, dpi, canvasScale) : 12f;
        float headH = handset ? Mm(8f, dpi, canvasScale) : 80f;
        float panelW = handset ? Mm(c.handset_panel_mm, dpi, canvasScale) : c.side_panel_px;
        panelW = Mathf.Min(panelW, canvas.x * 0.4f);
        f.buttonH = handset ? Mm(c.handset_button_mm, dpi, canvasScale) : 50f;
        f.heading = new Rect(m, canvas.y - m - headH, canvas.x - 2f * m, headH);
        float top = f.heading.y - gap;
        f.panel = new Rect(canvas.x - m - panelW, m, panelW, top - m);
        f.viewport = new Rect(m, m, f.panel.x - gap - m, top - m);
        float infoH = handset ? Mm(9f, dpi, canvasScale) : 120f;
        f.info = new Rect(f.panel.x, f.panel.yMax - infoH, panelW, infoH);
        float y = f.info.y - gap; int cols = handset ? 2 : 1;
        void Row(params Control[] ids)
        {
            float w = (panelW - (ids.Length - 1) * gap) / ids.Length;
            for (int i = 0; i < ids.Length; i++) f.controls.Add((ids[i], new Rect(f.panel.x + i * (w + gap), y - f.buttonH, w, f.buttonH)));
            y -= f.buttonH + gap;
        }
        if (cols == 1) { Row(Control.ZoomOut, Control.ZoomIn); Row(Control.Centre); Row(Control.Waypoint); Row(Control.MinimapTurn); Row(Control.FullTurn); Row(Control.Close); }
        else { Row(Control.ZoomOut, Control.ZoomIn); Row(Control.Centre, Control.Waypoint); Row(Control.MinimapTurn, Control.FullTurn); Row(Control.Close); }
        f.legend = new Rect(f.panel.x, f.panel.y, panelW, Mathf.Max(0f, y - f.panel.y));
        return f;
    }
}
