using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The kirana prototype's readable surfaces (his brief v3), made at start as small world-space boards in the game's flat
/// style: the SELF-CHECKOUT · PAY HERE sign over the kiosk, the kiosk's own screen (idle line plus the live basket
/// count and total), the drinks fridge's lit cola sign, and one price ticket per run of the same product on the shelf
/// edge (the price and a short name, under the run's first column). Tickets and signs are permanent fittings: they stay
/// when a run is sold out. Holds no static state.
/// </summary>
public class KiranaProtoSigns : MonoBehaviour
{
    public KiranaProtoGame game;
    [Tooltip("The kiosk body (sign above it) and its screen (the live display).")]
    public Renderer kioskBody, kioskScreen;
    [Tooltip("The fridge's sign panel.")]
    public Renderer fridgeSign;

    TextMeshProUGUI _kioskLine;
    public int Tickets { get; private set; }
    public string KioskText => _kioskLine ? _kioskLine.text : "";

    UITheme T => UITheme.Active;

    void Start()
    {
        // every shop's checkout (v4: each open shop has its own): the PAY HERE board on the wall above the kiosk (v5d).
        foreach (var ck in game.Targets)
        {
            if (ck.kind != ShopTarget.Kind.Checkout) continue;
            bool main = ck.shopId == game.shopInsideId;
            Renderer body = main ? kioskBody : null, screen = main ? kioskScreen : ck.GetComponent<Renderer>();
            if (!main && ck.shown != null)
                foreach (var r in ck.shown)
                {
                    if (r && r.name.StartsWith("KIOSK_body")) body = r;
                    if (r && r.name.StartsWith("KIOSK_screen")) screen = r;          // v5d: every shop's screen reads "pay here"
                }
            Vector3 nOut = ck.Out;
            if (body)
            {
                // v5d (his note: the board stood edge-on across the aisle): printed flat on the wall above the kiosk, facing
                // into the shop. Where the shop has its yellow wall plate (SIGN_paybar_*), the words go on that plate.
                var b = body.bounds;
                Renderer plate = null; float best = 1.5f;
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.name.StartsWith("SIGN_paybar") && (r.bounds.center - b.center).magnitude < best) { plate = r; best = (r.bounds.center - b.center).magnitude; }
                float ext(Bounds q) => Mathf.Abs(q.extents.x * nOut.x) + Mathf.Abs(q.extents.z * nOut.z);
                Vector3 c; float w, h;
                if (plate)
                {
                    var pb = plate.bounds;
                    c = pb.center + nOut * (ext(pb) + 0.003f);
                    Vector3 side = Vector3.Cross(Vector3.up, nOut).normalized;
                    w = Mathf.Abs(Vector3.Dot(pb.size, new Vector3(Mathf.Abs(side.x), 0, Mathf.Abs(side.z)))) * 0.98f; h = pb.size.y * 0.95f;
                }
                else
                {
                    c = new Vector3(b.center.x, b.min.y + 2.05f, b.center.z) - nOut * (ext(b) - 0.006f);   // the wall behind the kiosk
                    w = 1.0f; h = 0.2f;
                }
                var sign = Board("Sign_SelfCheckout", c, nOut, w, h, 1400 * w / 1.15f, T.accent);
                var words = Label(sign, "SELF-CHECKOUT  ·  PAY HERE", 150, T.background, FontStyles.Bold);
                words.textWrappingMode = TextWrappingModes.NoWrap;
                words.enableAutoSizing = true; words.fontSizeMin = 20f; words.fontSizeMax = 150f;   // fills the plate, never spills
            }
            if (screen)
            {
                Vector3 nh = nOut;                                         // the screen leans back: its normal tilts up
                var b = screen.bounds;
                Vector3 side = Vector3.Cross(Vector3.up, nh).normalized;
                float w0 = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0, Mathf.Abs(side.z))));
                float d0 = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(nh.x), 0, Mathf.Abs(nh.z))));
                float h0 = b.size.y;
                Vector3 n = (nh * h0 + Vector3.up * d0).normalized;
                var scr = Board("KioskScreen", b.center + n * 0.008f, n, w0 * 0.88f, Mathf.Sqrt(h0 * h0 + d0 * d0) * 0.84f, 700, new Color(0.07f, 0.09f, 0.1f));
                var line = Label(scr, "", 62, T.textPrimary, FontStyles.Normal);
                string shop = ck.shopId;
                if (main) _kioskLine = line;
                game.Ledger.Changed += _ => UpdateKiosk(line, shop);
                UpdateKiosk(line, shop);
            }
        }
        if (fridgeSign)
        {
            var door = System.Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.Door && !string.IsNullOrEmpty(t.shopId));   // the shop's fridge, not a home's
            Vector3 n = door ? door.Out : -fridgeSign.transform.forward;
            var b = fridgeSign.bounds;
            Vector3 side = Vector3.Cross(Vector3.up, n).normalized;
            float w0 = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0, Mathf.Abs(side.z))));
            var s = Board("Sign_Fridge", b.center + n * 0.004f, n, w0 * 0.98f, b.size.y * 0.95f, 900, new Color(0.62f, 0.07f, 0.07f));
            Label(s, "<b>BASIN FIZZ</b>\n<size=55%>ICE COLD DRINKS</size>", 150, new Color(1f, 0.97f, 0.92f), FontStyles.Normal);
            var l = new GameObject("FridgeSignLight").AddComponent<Light>();
            l.type = LightType.Point; l.range = 1.6f; l.intensity = 1.2f; l.color = new Color(1f, 0.55f, 0.5f); l.shadows = LightShadows.None;
            l.transform.position = b.center + n * 0.3f;
            if (door)
            {
                var inside = new GameObject("FridgeInsideLight").AddComponent<Light>();
                inside.type = LightType.Point; inside.range = 1.1f; inside.intensity = 1.6f; inside.color = new Color(0.85f, 0.93f, 1f); inside.shadows = LightShadows.None;
                inside.transform.position = new Vector3(b.center.x, b.min.y - 0.12f, b.center.z) - n * 0.22f;
            }
        }
        MakeTickets();
    }

    static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    static Vector3 Facing(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from; d.y = 0f;
        return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
    }

    void UpdateKiosk(TextMeshProUGUI line, string shopId)
    {
        if (!line) return;
        var L = game.Ledger;
        long total = 0; int n = 0;
        foreach (var l in L.Unpaid(shopId)) { total += l.Total; n++; }
        string accent = ColorUtility.ToHtmlStringRGB(T.accent);
        string name = L.ShopOf(shopId)?.name ?? "";
        line.text = $"<color=#{accent}><b>Review your basket\nand pay here</b></color>\n<size=60%>{name}</size>\n<size=75%>" +
                    (n == 0 ? "Basket empty" : $"Basket: {n} item{(n == 1 ? "" : "s")} · {total:N0} credits") + "</size>";
    }

    /// <summary>A flat board facing <paramref name="normal"/>: a world-space canvas <paramref name="px"/> pixels wide.</summary>
    RectTransform Board(string name, Vector3 centre, Vector3 normal, float widthM, float heightM, float px, Color bg)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(transform, false);
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        float scale = widthM / px;
        rt.sizeDelta = new Vector2(px, heightM / scale);
        rt.localScale = Vector3.one * scale;
        rt.SetPositionAndRotation(centre, Quaternion.LookRotation(-normal, Vector3.up));
        var p = UIKit.Panel(rt, "Back", UIKit.PanelTone.Raised);
        p.color = bg; p.borderColor = new Color(0, 0, 0, 0.35f);
        Fill(p.rectTransform);
        return rt;
    }

    TextMeshProUGUI Label(RectTransform board, string text, float size, Color col, FontStyles style)
    {
        var t = UIKit.Text(board, "Text", text, UIKit.TextRole.Body, null, true);
        Fill(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(8, 4); t.rectTransform.offsetMax = new Vector2(-8, -4);
        t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMin = 8; t.fontSizeMax = size;
        t.color = col; t.fontStyle = style; t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    /// <summary>Price tickets (v5e, his brief: a few dozen objects, not thousands): one strip per shelf row (one
    /// canvas, so one batch), with a ticket for each run (the same product side by side) under its first column. A
    /// strip goes under the shop's stock holder when there is one, so it hides with the stock away from the shop.</summary>
    void MakeTickets()
    {
        var first = new Dictionary<string, ShopTarget>();
        foreach (var t in game.Targets)
        {
            if (t.kind != ShopTarget.Kind.ShelfSlot || string.IsNullOrEmpty(t.ticketGroup)) continue;
            if (!first.TryGetValue(t.ticketGroup, out var f) || string.CompareOrdinal(t.name, f.name) < 0) first[t.ticketGroup] = t;
        }
        const float S = 1f / 3000f;                                            // metres per canvas unit
        var strips = new Dictionary<string, RectTransform>();
        foreach (var kv in first.OrderBy(k => k.Key, System.StringComparer.Ordinal))
        {
            var t = kv.Value;
            var b = t.Col.bounds;
            Vector3 n = t.Out;
            float ext = Mathf.Abs(Vector3.Dot(b.extents, n));
            Vector3 side = Vector3.Cross(Vector3.up, n).normalized;           // left to right as the customer sees it
            float half = Mathf.Abs(Vector3.Dot(b.extents, side));
            Vector3 pos = b.center + n * (ext + 0.03f) + side * (-half + 0.05f);    // on the shelf's front strip, under the row's first column
            pos.y = b.min.y - 0.012f;
            int cut = kv.Key.LastIndexOf('/');
            string row = (cut > 0 ? kv.Key.Substring(0, cut) : kv.Key) + $"|{Mathf.RoundToInt(n.x)},{Mathf.RoundToInt(n.z)}";
            if (!strips.TryGetValue(row, out var strip))
            {
                var go = new GameObject("Tickets_" + row.Replace('/', '_'), typeof(RectTransform), typeof(Canvas));
                Transform holder = null;
                if (t.shown != null) foreach (var r in t.shown) if (r) { for (var q = r.transform.parent; q; q = q.parent) if (q.name.StartsWith("Stock_")) { holder = q; break; } if (holder) break; }
                go.transform.SetParent(holder ? holder : transform, false);
                go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                strip = (RectTransform)go.transform;
                strip.sizeDelta = new Vector2(10, 10); strip.localScale = Vector3.one * S;
                strip.SetPositionAndRotation(pos, Quaternion.LookRotation(-n, Vector3.up));
                strips[row] = strip;
            }
            var tk = UIKit.Panel(strip, "Ticket", UIKit.PanelTone.Raised);
            tk.color = new Color(0.98f, 0.93f, 0.62f); tk.borderColor = new Color(0, 0, 0, 0.35f);
            var rt = tk.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(0.095f / S, 0.042f / S);
            Vector3 local = strip.InverseTransformPoint(pos); rt.anchoredPosition = new Vector2(local.x, local.y);
            string name = t.label.Length > 16 ? t.label.Substring(0, 15) + "…" : t.label;
            var tx = UIKit.Text(rt, "Text", $"<b>{t.price}</b> <size=45%>{name}</size>", UIKit.TextRole.Body, null, true);
            Fill(tx.rectTransform); tx.rectTransform.offsetMin = new Vector2(8, 4); tx.rectTransform.offsetMax = new Vector2(-8, -4);
            tx.fontSize = 100; tx.enableAutoSizing = true; tx.fontSizeMin = 8; tx.fontSizeMax = 100;
            tx.color = new Color(0.08f, 0.08f, 0.08f); tx.alignment = TextAlignmentOptions.Center; tx.textWrappingMode = TextWrappingModes.Normal;
            Tickets++;
        }
        Strips = strips.Count;
    }

    /// <summary>Price strips made (one canvas each).</summary>
    public int Strips { get; private set; }
}
