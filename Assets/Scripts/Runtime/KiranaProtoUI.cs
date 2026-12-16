using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// The kirana prototype's screens, built in code with <see cref="UIKit"/> in the game's flat amber style: the compact
/// prompt beside the target (the current device's Interact binding, rewritten on a device change), the centre dot,
/// one basket screen in two modes (his brief v3): My basket (B, anywhere while shopping) and the self-checkout (at the
/// kiosk). Both list this visit's goods with Put back one per line, earlier unpaid exits apart and labelled, subtotal,
/// the named tax and total; the till adds Continue shopping, Cash, Card and a final confirmation showing the amount,
/// then the receipt. Also a status panel (Tab), a help view (H) and short notices.
/// Holds no static state.
/// </summary>
[DefaultExecutionOrder(10)]
public class KiranaProtoUI : MonoBehaviour
{
    public KiranaProtoGame game;
    public bool CheckoutOpen => _checkout && _checkout.gameObject.activeSelf;
    public string PromptText { get; private set; } = "";
    public string CheckoutText { get; private set; } = "";

    UITheme T => UITheme.Active;
    public enum Mode { Basket, Till }
    public Mode OverlayMode { get; private set; }
    public bool Confirming { get; private set; }
    RectTransform _root, _checkout, _status, _prompt, _helpPanel;
    FlatRect _dot;
    TextMeshProUGUI _promptText, _toast, _help, _statusText, _helpText;
    bool _helpOn;
    float _toastUntil;
    string _checkoutShop;
    ShopLedger.Method _method = ShopLedger.Method.Cash;
    string _message = "";
    string _receiptShown;
    bool _statusOn;
    float _f9 = -10f;

    void NewProfile()
    {
        var f = game.Ledger.ProfileFile;
        game.Ledger.SaveEnabled = false;
        if (System.IO.File.Exists(f)) System.IO.File.Copy(f, f + ".old", true);
        System.IO.File.Delete(f);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)                            // a test scene played in the editor, not in the Build Settings
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            return;
        }
#endif
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
    }

    void Start()
    {
        if (!FindAnyObjectByType<EventSystem>())
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }
        var cgo = new GameObject("KiranaCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        _root = (RectTransform)cgo.transform;

        var dot = _dot = KesarUI.Box(_root, "Dot", KesarUI.Ivory, KesarUI.Ink);
        dot.borderPixels = 1.5f;
        UIKit.Anchor(dot.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f); dot.rectTransform.sizeDelta = new Vector2(7, 7);

        var p = KesarUI.Box(_root, "Prompt");
        _prompt = p.rectTransform;
        _prompt.anchorMin = _prompt.anchorMax = Vector2.zero; _prompt.pivot = new Vector2(0.5f, 1f);
        UIKit.Row(p, 0f, new RectOffset(16, 16, 9, 9), TextAnchor.MiddleCenter);
        var fit = p.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _promptText = KesarUI.Text(_prompt, "Text", "", KesarUI.Role.Body);
        _promptText.textWrappingMode = TextWrappingModes.NoWrap;
        _prompt.gameObject.SetActive(false);
        if (KesarUI.Touch)                                   // on touch the prompt itself is the action (no key to show)
        {
            p.raycastTarget = true;
            var pb = p.gameObject.AddComponent<Button>(); pb.targetGraphic = p; pb.transition = Selectable.Transition.None;
            pb.onClick.AddListener(() => { var tt = game.interactor.Target; if (tt && !AnyScreenOpen) game.Use(tt, System.Guid.NewGuid().ToString("N")); });
        }

        _toast = KesarUI.Text(_root, "Toast", "", KesarUI.Role.Body);
        UIKit.Anchor(_toast.rectTransform, 0.5f, 0.12f, 0.5f, 0.12f); _toast.alignment = TextAlignmentOptions.Center;
        _toast.rectTransform.sizeDelta = new Vector2(1200, 40);

        var hint = KesarUI.Box(_root, "HelpHint");        // one short line on a solid backing
        _hintGo = hint.gameObject;
        UIKit.Anchor(hint.rectTransform, 0f, 0f, 0f, 0f); hint.rectTransform.pivot = Vector2.zero;
        hint.rectTransform.anchoredPosition = new Vector2(20, 18);
        UIKit.Row(hint, 0f, new RectOffset(14, 14, 7, 7), TextAnchor.MiddleLeft);
        var hfit = hint.gameObject.AddComponent<ContentSizeFitter>();
        hfit.horizontalFit = hfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _help = KesarUI.Text(hint.rectTransform, "Help", "", KesarUI.Role.Small, KesarUI.Ivory);
        _help.textWrappingMode = TextWrappingModes.NoWrap;

        var hp = KesarUI.Box(_root, "HelpView");
        _helpPanel = hp.rectTransform;
        UIKit.Anchor(_helpPanel, 0f, 0f, 0f, 0f); _helpPanel.pivot = Vector2.zero; _helpPanel.anchoredPosition = new Vector2(20, 70);
        UIKit.Column(hp, 8f, new RectOffset(24, 24, 18, 18));
        var hpfit = hp.gameObject.AddComponent<ContentSizeFitter>();
        hpfit.horizontalFit = hpfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        KesarUI.Heading(_helpPanel, "HELP", "", KesarUI.Role.Head);
        _helpText = KesarUI.Text(_helpPanel, "Text", "", KesarUI.Role.Body);
        _helpText.textWrappingMode = TextWrappingModes.NoWrap;
        _helpPanel.gameObject.SetActive(false);

        var st = KesarUI.Box(_root, "Status");
        _status = st.rectTransform;
        UIKit.Anchor(_status, 0f, 1f, 0f, 1f); _status.pivot = new Vector2(0f, 1f); _status.anchoredPosition = new Vector2(20, -20);
        UIKit.Column(st, 6f, new RectOffset(18, 18, 14, 14));
        var sfit = st.gameObject.AddComponent<ContentSizeFitter>();
        sfit.horizontalFit = sfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _statusText = KesarUI.Text(_status, "Text", "", KesarUI.Role.Small, KesarUI.Ivory);
        _statusText.textWrappingMode = TextWrappingModes.NoWrap;
        _status.gameObject.SetActive(false);

        var ck = KesarUI.Box(_root, "Checkout");
        _checkout = ck.rectTransform;
        UIKit.Anchor(_checkout, 0.5f, 0.5f, 0.5f, 0.5f); _checkout.sizeDelta = new Vector2(1000, 0);
        UIKit.Column(ck, 14f, new RectOffset(36, 36, 30, 30));
        var cfit = ck.gameObject.AddComponent<ContentSizeFitter>();
        cfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _checkout.gameObject.SetActive(false);

        Dash = gameObject.AddComponent<KesarDashboard>();
        Dash.game = game;
        GameInput.SchemeChanged += Refresh;
        Refresh();
    }

    /// <summary>The Kesar dashboard (Tab) and the home-storage screen.</summary>
    public KesarDashboard Dash { get; private set; }
    public bool AnyScreenOpen => CheckoutOpen || (Dash && Dash.Open);
    public void OpenStorage(string unitId) => Dash.ShowStorage(unitId);

    GameObject _hintGo;

    void OnDestroy() => GameInput.SchemeChanged -= Refresh;

    void Refresh()
    {
        _help.text = $"Help {Key2("H")}    Basket {Key2("B")}    Dashboard {Key2("Tab")}    Use {Key(GameAction.Interact)}";
        _helpText.text = HelpView();
    }

    string Key2(string k) => $"<color={KesarUI.Hex(KesarUI.Mint)}>[{k}]</color>";

    string Key(GameAction a)
    {
        if (KesarUI.Touch) return "";                        // touch: the prompt is a button, no key
        string k = InputPrompts.For(a);
        return GameInput.Scheme == InputScheme.KeyboardMouse || string.IsNullOrEmpty(k) ? $"<color={KesarUI.Hex(KesarUI.Mint)}>[{k}]</color>" : k;
    }

    string HelpView() =>
        "<b>Controls</b>\n" +
        "Move            arrows / WASD\n" +
        "Look            mouse, or J L I K\n" +
        $"Run             {Key(GameAction.Sprint)} tap\n" +
        $"Use, pick up    {Key(GameAction.Interact)}   (stand still, face the item)\n" +
        $"Put back        {Key(GameAction.Reload)}   (at the shelf it came from)\n" +
        $"My basket       {Key2("B")}   (put back one, see the total)\n" +
        $"Dashboard       {Key2("Tab")}   (wallet, bag, home storage, bills, crime)\n" +
        $"Free the mouse  {Key2("Esc")}   (click to take it back)\n" +
        $"Test cash +100  {Key2("F6")}     New profile  {Key2("F9")} twice     Quit  {Key2("F10")}";

    public void Toast(string what)
    {
        if (!_toast) return;
        _toast.text = what;
        _toastUntil = Time.unscaledTime + 3.5f;
    }

    void Update()
    {
        if (!_root) return;
        var kb = Keyboard.current;
        if (_toast.text.Length > 0 && Time.unscaledTime > _toastUntil) _toast.text = "";
        if (kb != null && kb.f8Key.wasPressedThisFrame) _statusOn = !_statusOn;          // the old developer status panel
        if (kb != null && kb.hKey.wasPressedThisFrame) { _helpOn = !_helpOn; _helpPanel.gameObject.SetActive(_helpOn); }
        if (kb != null && kb.bKey.wasPressedThisFrame && !(Dash && Dash.Open))
        {
            if (!CheckoutOpen) OpenBasket();
            else if (OverlayMode == Mode.Basket) CloseCheckout();
        }
        if (kb != null && kb.f6Key.wasPressedThisFrame) game.Ledger.AddCash(100);
        if (kb != null && kb.f10Key.wasPressedThisFrame) Application.Quit();
        if (kb != null && kb.f9Key.wasPressedThisFrame)
        {
            if (Time.unscaledTime - _f9 < 2f) NewProfile();
            else { _f9 = Time.unscaledTime; Toast("Press F9 again to start a new test profile (the old one is kept as .old)."); }
        }
        _status.gameObject.SetActive(_statusOn);
        if (_statusOn) _statusText.text = StatusText();
        UpdatePrompt();
        // the shop line (Help, Basket, Use) only where it applies (v4): inside a shop, or carrying unpaid goods
        bool shopHints = game.PlayerInside || CheckoutOpen || _helpOn || game.Ledger.D.lines.Exists(l => l.state == ShopLedger.LineState.InShop || l.state == ShopLedger.LineState.Exited);
        if (_hintGo && _hintGo.activeSelf != shopHints) _hintGo.SetActive(shopHints);
        if (!shopHints && _toast.text.Length > 0) _toast.text = "";                 // a shop's toast never follows the player out
        if (CheckoutOpen) CheckoutKeys(kb);
    }

    void UpdatePrompt()
    {
        var t = game.interactor.Target;
        string line = "";
        if (t && !AnyScreenOpen)
        {
            string what = game.PromptFor(t, out bool act, out string second);
            if (what.Length > 0) line = act ? $"{Key(GameAction.Interact)} {what}" : what;
            if (second.Length > 0) line += $"      {Key(GameAction.Reload)} {second}";
        }
        PromptText = line;
        bool show = line.Length > 0;
        bool can = show && line.Contains("[");                                    // the dot turns mint over something to use
        _dot.color = can ? KesarUI.Mint : KesarUI.Ivory;
        _dot.rectTransform.sizeDelta = can ? new Vector2(12, 12) : new Vector2(7, 7);
        if (_prompt.gameObject.activeSelf != show) _prompt.gameObject.SetActive(show);
        if (!show) return;
        _promptText.text = line;
        var cam = Camera.main;
        if (!cam) return;
        Vector3 sp = cam.WorldToScreenPoint(t.PromptAnchor);
        float s = _root.rect.width / Mathf.Max(1, Screen.width);
        Vector2 pos = new Vector2(sp.x * s, sp.y * s - 14f);
        float w = _prompt.rect.width * 0.5f;
        pos.x = Mathf.Clamp(pos.x, w + 10f, _root.rect.width - w - 10f);
        pos.y = Mathf.Clamp(pos.y, _prompt.rect.height + 10f, _root.rect.height - 10f);
        _prompt.anchoredPosition = pos;
    }

    // ------------------------------------------------------------------ checkout

    public void OpenCheckout(string shopId) => Open(shopId, Mode.Till);
    public void OpenBasket() => Open(game.shopInsideId, Mode.Basket);

    void Open(string shopId, Mode mode)
    {
        _checkoutShop = shopId; _message = ""; _receiptShown = null; OverlayMode = mode; Confirming = false;
        _method = game.Ledger.D.cash >= Due(shopId) ? ShopLedger.Method.Cash : ShopLedger.Method.Card;
        _checkout.gameObject.SetActive(true);
        _glitchNext = true;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        BuildCheckout();
    }

    public void CloseCheckout()
    {
        _checkout.gameObject.SetActive(false);
        Confirming = false;
        if (!Application.isBatchMode) Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
        game.interactor.ResetStillness();
    }

    long Due(string shop) { long d = 0; foreach (var l in game.Ledger.Unpaid(shop)) d += l.Total; return d; }

    void CheckoutKeys(Keyboard kb)
    {
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame)
        {
            if (Confirming && _receiptShown == null) { Confirming = false; _message = ""; BuildCheckout(); }
            else CloseCheckout();
            return;
        }
        if (_receiptShown != null) { if (kb.enterKey.wasPressedThisFrame) CloseCheckout(); return; }
        if (OverlayMode != Mode.Till) return;
        if (kb.digit1Key.wasPressedThisFrame) ChooseMethod(ShopLedger.Method.Cash);
        if (kb.digit2Key.wasPressedThisFrame) ChooseMethod(ShopLedger.Method.Card);
        if (kb.enterKey.wasPressedThisFrame) { if (Confirming) Confirm(); else ChooseMethod(_method); }
    }

    /// <summary>Picks cash or card and shows the final confirmation with the amount (nothing is charged yet).</summary>
    public void ChooseMethod(ShopLedger.Method m) { _method = m; _message = ""; Confirming = Due(_checkoutShop) > 0; BuildCheckout(); }

    /// <summary>The basket's and the till's Put back one: the same ledger operation as the shelf's put back.</summary>
    public string PutBackOne(string itemId)
    {
        string r = game.Ledger.ReturnOneOf(System.Guid.NewGuid().ToString("N"), _checkoutShop, itemId);
        if (!r.StartsWith("ok:")) _message = "Could not put it back: " + r.Substring(r.IndexOf(':') + 1);
        Confirming = false;
        BuildCheckout();
        return r;
    }

    /// <summary>One confirm: one payment request with a fresh id (a failed one changes nothing and can be retried).</summary>
    public string Confirm()
    {
        string r = game.Ledger.Pay(System.Guid.NewGuid().ToString("N"), _checkoutShop, _method);
        if (r.StartsWith("ok:")) _receiptShown = r.Substring(3);
        else if (r == "refused:insufficient")
            _message = $"Not enough {(_method == ShopLedger.Method.Cash ? "cash" : "on the card")}: {Due(_checkoutShop):N0} needed, " +
                       $"{game.Ledger.Balance(_method):N0} available. Nothing was charged; the bill is unchanged.";
        else if (r == "refused:nothing to pay") _message = "Nothing to pay at this shop.";
        BuildCheckout();
        return r;
    }

    bool _glitchNext;

    TextMeshProUGUI KTxt(Transform parent, string name, string text, UIKit.TextRole role)
    {
        var r = role switch { UIKit.TextRole.Heading => KesarUI.Role.Head, UIKit.TextRole.Caption => KesarUI.Role.Small, UIKit.TextRole.Label => KesarUI.Role.Head, _ => KesarUI.Role.Body };
        var t = KesarUI.Text(parent, name, text, r);
        if (role == UIKit.TextRole.Label) t.fontSize = 22;
        return t;
    }

    void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }

    TextMeshProUGUI Row(string left, string right, UIKit.TextRole role = UIKit.TextRole.Body, Color? col = null, string button = null, UnityEngine.Events.UnityAction act = null)
    {
        var r = UIKit.Rect(_checkout, "Row");
        UIKit.Row(r, 16f, null, TextAnchor.MiddleLeft);
        var kr = role == UIKit.TextRole.Heading ? KesarUI.Role.Head : KesarUI.Role.Body;
        var a = KesarUI.Text(r, "L", left, kr); UIKit.Size(a, flexWidth: 1);
        var b = KesarUI.Text(r, "R", right, kr);
        b.alignment = TextAlignmentOptions.Right;
        UIKit.Size(b, width: role == UIKit.TextRole.Heading ? 420 : 150);           // the total has its currency: one line, never broken
        if (col.HasValue) a.color = b.color = col.Value;
        a.textWrappingMode = TextWrappingModes.Normal;
        if (button != null)
        {
            var btn = KesarUI.Button(r, "PutBack", button, "", act != null ? () => act() : (System.Action)null);
            UIKit.Size(btn, width: 210);
        }
        return a;
    }

    void BuildCheckout()
    {
        Clear(_checkout);
        var L = game.Ledger;
        var shop = L.ShopOf(_checkoutShop);
        var country = L.CountryOf(shop.country);
        var sb = new StringBuilder();
        bool till = OverlayMode == Mode.Till;
        KesarUI.Heading(_checkout, till ? "SELF" : "MY", till ? "CHECKOUT." : "BASKET.", KesarUI.Role.Head).GetComponent<KesarGlitch>().seconds = _glitchNext ? 0.45f : 0f;
        _glitchNext = false;
        KTxt(_checkout, "Shop", shop.name, UIKit.TextRole.Body);
        KTxt(_checkout, "Currency", $"Prices in {country.currency} (provisional name). Tax: {country.taxName} {country.taxBasisPoints / 100f:0.#}% on each line.", UIKit.TextRole.Caption);
        sb.AppendLine((till ? "TILL " : "BASKET ") + shop.name);

        if (_receiptShown != null)
        {
            var r = L.D.receipts.Find(x => x.receiptId == _receiptShown);
            KTxt(_checkout, "Receipt", "Receipt " + r.receiptId, UIKit.TextRole.Label);
            foreach (var g in Group(L.D.lines.FindAll(l => l.receiptId == r.receiptId))) Row(g.label, g.amount);
            Row("Subtotal", r.subtotal.ToString("N0"));
            Row($"{country.taxName} {country.taxBasisPoints / 100f:0.#}%", r.tax.ToString("N0"));
            Row("Total paid", $"{r.total:N0} {country.currency}", UIKit.TextRole.Heading);
            KTxt(_checkout, "Method", $"Paid by {r.method}. Paid goods stay yours and never appear on a bill again.", UIKit.TextRole.Caption);
            KesarUI.Button(_checkout, "Close", "Done", "Enter", CloseCheckout, true);
            sb.AppendLine($"RECEIPT {r.receiptId} total {r.total} {r.method}");
            CheckoutText = sb.ToString();
            return;
        }

        var visit = L.LinesOf(_checkoutShop, ShopLedger.LineState.InShop);
        var earlier = L.LinesOf(_checkoutShop, ShopLedger.LineState.Exited);
        long sub = 0, tax = 0;
        foreach (var l in visit) { sub += l.unit; tax += l.tax; }
        foreach (var l in earlier) { sub += l.unit; tax += l.tax; }

        if (Confirming && sub + tax > 0)
        {
            string how = _method == ShopLedger.Method.Cash ? "cash" : "card";
            long bal = L.Balance(_method);
            KTxt(_checkout, "ConfirmHead", "Confirm payment", UIKit.TextRole.Label);
            KTxt(_checkout, "ConfirmAmount", $"Pay {sub + tax:N0} {country.currency} by {how}?", UIKit.TextRole.Heading);
            KTxt(_checkout, "ConfirmDetail", $"{visit.Count + earlier.Count} item(s): {sub:N0} + {tax:N0} tax.   " +
                (_method == ShopLedger.Method.Cash ? $"Cash carried {bal:N0}" : $"Card (bank) {bal:N0}") +
                (bal >= sub + tax ? $" → {bal - sub - tax:N0} after." : " — not enough."), UIKit.TextRole.Body);
            if (_message.Length > 0) KTxt(_checkout, "Message", _message, UIKit.TextRole.Body).color = KesarUI.Alarm;
            var row = UIKit.Rect(_checkout, "ConfirmButtons");
            UIKit.Row(row, 16f, null, TextAnchor.MiddleLeft);
            var back = KesarUI.Button(row, "Back", "Back", "Esc", () => { Confirming = false; _message = ""; BuildCheckout(); });
            var ok = KesarUI.Button(row, "ConfirmPay", $"Pay {sub + tax:N0} by {how}", "Enter", () => Confirm(), true);
            UIKit.Size(back, flexWidth: 1); UIKit.Size(ok, flexWidth: 2);
            sb.AppendLine($"CONFIRM {sub + tax} {how}");
            if (_message.Length > 0) sb.AppendLine("MESSAGE " + _message);
            CheckoutText = sb.ToString();
            return;
        }

        if (visit.Count + earlier.Count == 0)
        {
            KTxt(_checkout, "Empty", till ? "Nothing to pay at this shop." : "Your basket is empty.", UIKit.TextRole.Body);
            sb.AppendLine("EMPTY");
        }
        if (visit.Count > 0)
        {
            KTxt(_checkout, "VisitHead", "This visit", UIKit.TextRole.Label);
            var back = L.Returnable(_checkoutShop);
            foreach (var g in Group(visit))
            {
                string id = g.itemId;
                bool can = back.Exists(l => l.itemId == id);
                Row(g.label, g.amount, UIKit.TextRole.Body, null, "Put back one", can ? () => PutBackOne(id) : (UnityEngine.Events.UnityAction)null);
                sb.AppendLine($"VISIT {g.label} {g.amount}");
            }
        }
        if (earlier.Count > 0)
        {
            KTxt(_checkout, "EarlierHead", "Earlier unpaid bill · taken out without paying (cannot be put back here)", UIKit.TextRole.Label).color = KesarUI.Amber;
            foreach (var g in Group(earlier)) { Row(g.label, "Unpaid " + g.amount, UIKit.TextRole.Body, KesarUI.Amber); sb.AppendLine($"EARLIER {g.label} {g.amount}"); }
        }
        if (sub + tax > 0)
        {
            Row("Subtotal", sub.ToString("N0"));
            Row($"{country.taxName} {country.taxBasisPoints / 100f:0.#}%", tax.ToString("N0"));
            Row("Total", $"{sub + tax:N0} {country.currency}", UIKit.TextRole.Heading);
            sb.AppendLine($"SUBTOTAL {sub} TAX {tax} TOTAL {sub + tax}");
        }
        if (_message.Length > 0) { KTxt(_checkout, "Message", _message, UIKit.TextRole.Body).color = KesarUI.Alarm; sb.AppendLine("MESSAGE " + _message); }
        if (till)
        {
            var row = UIKit.Rect(_checkout, "Actions");
            UIKit.Row(row, 16f, null, TextAnchor.MiddleLeft);
            var cont = KesarUI.Button(row, "Continue", "Continue shopping", "Esc", CloseCheckout);
            UIKit.Size(cont, flexWidth: 1);
            if (sub + tax > 0)
            {
                var cash = KesarUI.Button(row, "Cash", $"Cash · {L.D.cash:N0} carried", "1", () => ChooseMethod(ShopLedger.Method.Cash), true);
                var card = KesarUI.Button(row, "Card", $"Card · {L.D.card:N0} in bank", "2", () => ChooseMethod(ShopLedger.Method.Card), true);
                UIKit.Size(cash, flexWidth: 1); UIKit.Size(card, flexWidth: 1);
            }
        }
        else
        {
            KTxt(_checkout, "TillHint", "Pay at the self-checkout by the door (SELF-CHECKOUT · PAY HERE).", UIKit.TextRole.Caption);
            KesarUI.Button(_checkout, "Close", "Back to shopping", "B / Esc", CloseCheckout);
        }
        CheckoutText = sb.ToString();
    }

    struct Grouped { public string itemId, label, amount; }

    List<Grouped> Group(List<ShopLedger.Line> lines)
    {
        var order = new List<string>(); var qty = new Dictionary<string, int>(); var unit = new Dictionary<string, long>();
        foreach (var l in lines)
        {
            if (!qty.ContainsKey(l.itemId)) { order.Add(l.itemId); qty[l.itemId] = 0; unit[l.itemId] = l.unit; }
            qty[l.itemId]++;
        }
        var res = new List<Grouped>();
        foreach (var id in order)
            res.Add(new Grouped { itemId = id, label = $"{game.Ledger.ItemOf(id)?.name ?? id}  ×{qty[id]}  @ {unit[id]}", amount = (qty[id] * unit[id]).ToString("N0") });
        return res;
    }

    // ------------------------------------------------------------------ status

    string StatusText()
    {
        var L = game.Ledger; var sb = new StringBuilder();
        string c = KiranaProtoGame.Country;
        sb.AppendLine($"<b>Test profile</b>   cash {L.D.cash:N0}   card {L.D.card:N0}   {L.Currency(c)}");
        sb.AppendLine($"In shop: {(game.PlayerInside ? L.ShopOf(game.shopInsideId).name + $" (visit {L.D.currentVisit})" : "no")}");
        sb.AppendLine("<b>Inventory</b>");
        if (L.D.inventory.Count == 0) sb.AppendLine("  (empty)");
        foreach (var o in L.D.inventory) sb.AppendLine($"  {L.ItemOf(o.itemId)?.name ?? o.itemId}  [{o.status}]  {o.pickupId}");
        sb.AppendLine("<b>Bills</b> (unpaid)");
        bool any = false;
        foreach (var s in L.D.shops)
        {
            var v = L.LinesOf(s.shopId, ShopLedger.LineState.InShop); var e = L.LinesOf(s.shopId, ShopLedger.LineState.Exited);
            if (v.Count + e.Count == 0) continue;
            long tv = 0, te = 0; foreach (var l in v) tv += l.Total; foreach (var l in e) te += l.Total;
            sb.AppendLine($"  {s.name}: this visit {tv:N0}, unpaid exits {te:N0}"); any = true;
        }
        if (!any) sb.AppendLine("  none");
        sb.AppendLine($"<b>Unpaid-shop offences</b> (Sura): {L.ActiveOffences(c)}   outstanding from exits {L.OutstandingExited(c):N0}   bills {L.OpenBills(c).Count}");
        sb.AppendLine($"<b>Household-theft incidents</b>: {L.D.incidents.Count}");
        foreach (var i in L.D.incidents) sb.AppendLine($"  {i.incidentId}: {L.ItemOf(i.itemId)?.name} of {i.ownerId} at {i.placeId}");
        sb.AppendLine($"<b>Receipts</b>: {L.D.receipts.Count}");
        foreach (var r in L.D.receipts) sb.AppendLine($"  {r.receiptId}: {r.total:N0} by {r.method} at {L.ShopOf(r.shopId)?.name}");
        sb.Append($"<size=80%>Reach: {(game.interactor.Target ? game.interactor.Target.targetId : game.interactor.Reason)}</size>");
        return sb.ToString();
    }
}
