using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A page of the dashboard. A system adds its own with <see cref="KesarDash.Register"/>; the dashboard itself knows none of them.</summary>
public sealed class KesarDashSection
{
    public string id, group, title, icon; public int order;
    /// <summary>Draws the page; <c>side</c> is the panel at the right (left empty, it is not shown).</summary>
    public Action<KesarDash, RectTransform, RectTransform> draw;
    /// <summary>Set while its system is not in the game: the page says this, and nothing else.</summary>
    public string later;
}

/// <summary>
/// The dashboard (Tab): the pages at the left, one page in the middle, what belongs to it at the right. The numbers are read from their owners when
/// the page is drawn, and again when an owner says it changed. The world clock goes on (TIME-005 stops it only for the Esc pause).
/// </summary>
public sealed class KesarDash : KesarScreen
{
    static readonly List<KesarDashSection> _sections = new List<KesarDashSection>(); static string _last = "overview";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _sections.Clear(); _last = "overview"; KesarDashPages.Add(); }
    /// <summary>Adds a page, or takes the place of the one with the same id (a system that arrives replaces its "not yet" page).</summary>
    public static void Register(KesarDashSection s) { _sections.RemoveAll(x => x.id == s.id); _sections.Add(s); _sections.Sort((a, b) => a.order.CompareTo(b.order)); }
    public static IReadOnlyList<KesarDashSection> Sections => _sections;

    string _at; RectTransform _body, _side, _nav; TextMeshProUGUI _clock; long _minute = -1; bool _again; readonly Dictionary<string, Button> _rows = new Dictionary<string, Button>();
    /// <summary>TIME-005 (Ishaan 2026-12-27): the personal dashboard stops the world clock in single player like the Esc pause, and the
    /// clock runs again when it closes; in multiplayer the host's clock decides (KesarClock.StoppedByPause, NetSession.IsAuthority).</summary>
    public override bool StopsClock => true;
    public KesarDash(string page = null) { _at = page ?? _last; if (_sections.All(s => s.id != _at)) _at = "overview"; }
    public string At => _at;

    public override void Build(RectTransform r)
    {
        KesarCredits.Changed -= Again; KesarCredits.Changed += Again; _rows.Clear(); _minute = -1; var ink = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(ink.rectTransform, 0, 0, 1, 1); ink.raycastTarget = true; KesarUI.Grid(ink.rectTransform, 48);
        var top = KesarUI.Rect(r, "Top"); KesarUI.At(top, 0, 1, 1, 1, 48, -96, 48, 24); UIKit.Row(top, 18f); var h = KesarUI.Heading(top, "KESAR", ""); h.fontSize = 44; UIKit.Size(h, flexWidth: 1); Tag(top, "pin", Place()); _clock = Tag(top, "clock", " "); Tag(top, "coins", KesarText.Money(KesarCredits.Balance)).name = "Money";
        var nav = KesarUI.Card(r, "Pages", null, null); KesarUI.At(nav, 0, 0, 0, 1, 48, 88, -400, 112); nav.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 4, 8, 8); _nav = KesarUI.Scroll(nav, "Scroll", 1); UIKit.Size(_nav.parent.GetComponent<RectTransform>(), flexWidth: 1, flexHeight: 1); string g = null;
        foreach (var s in _sections)
        {
            if (s.group != g) { g = s.group; var t = KesarUI.Text(_nav, "Group", KesarText.T(g).ToUpperInvariant(), KesarUI.Role.Head, KesarUI.Mint); t.fontSize = 19; } string id = s.id; var b = KesarUI.NavRow(_nav, s.title, s.icon, KesarText.T(s.title), "", () => Show(id), s.id == _at, 50); if (s.later != null) b.transform.Find("Caption").GetComponent<TextMeshProUGUI>().color = KesarUI.Muted; _rows[id] = b; if (id == _at) first = b.gameObject;
        }
        _body = KesarUI.Rect(r, "Body"); _side = KesarUI.Rect(r, "Side"); Draw(); var hints = KesarUI.Hints(r, ("Arrows", KesarText.T("Move")), (InputPrompts.Confirm, KesarText.T("Open")), ($"{KesarKeys.Label("altLeft")} {KesarKeys.Label("altRight")}", KesarText.T("Next page")), (KesarKeys.Label(KesarKeys.Dashboard), KesarText.T(Ui.Stack.Count > 1 ? "Back" : "Resume"))); KesarUI.At(hints, 0, 0, 1, 0, 48, 18, 48, -72);
    }

    static TextMeshProUGUI Tag(RectTransform p, string icon, string words) { var b = KesarUI.Box(p, "Tag", KesarUI.Panel, KesarUI.Line); UIKit.Row(b, 10f, new RectOffset(14, 16, 6, 6)); KesarUI.Sprite(b.rectTransform, "Icon", KesarSprites.Get(icon), 26); var t = KesarUI.Text(b.rectTransform, "Text", words, KesarUI.Role.Body); t.textWrappingMode = TextWrappingModes.NoWrap; return t; }
    public static string Place() { var u = KesarScreens.Instance; if (!u || !u.Player) return ""; var at = WorldStreamer.ToTrue(u.Player.transform.position); return KesarSaveInfo.PlaceName(new Vector2(at.x, at.z)); }

    public void Show(string id)
    {
        if (_sections.All(s => s.id != id)) return;
        if (_rows.TryGetValue(_at, out var old)) Current(old, false); _at = _last = id; if (_rows.TryGetValue(id, out var now)) { Current(now, true); first = now.gameObject; Ui.Focus(first); } Draw();
    }
    void Current(Button b, bool on) { var f = b.GetComponent<FlatRect>(); f.color = on ? KesarUI.Raised : new Color(0, 0, 0, 0); f.stripeSide = on ? FlatRect.Side.Left : FlatRect.Side.None; f.stripeColor = KesarUI.Mint; f.stripePixels = 5f; b.transform.Find("Caption").GetComponent<TextMeshProUGUI>().color = on ? KesarUI.Mint : _sections.First(s => _rows[s.id] == b).later != null ? KesarUI.Muted : KesarUI.Ivory; }

    void Draw()
    {
        KesarUI.Clear(_body); KesarUI.Clear(_side); foreach (var o in new[] { _body, _side }) { var lg = o.GetComponent<VerticalLayoutGroup>(); if (!lg) lg = UIKit.Column(o, 20f); lg.childForceExpandHeight = false; } var s = _sections.First(x => x.id == _at);
        if (s.later != null) KesarUI.Empty(_body, s.icon, KesarText.T(s.title), KesarText.T(s.later)); else s.draw(this, _body, _side);
        bool side = _side.Cast<Transform>().Any(t => t.gameObject.activeSelf); _side.gameObject.SetActive(side); KesarUI.At(_side, 1, 0, 1, 1, -520, 88, 48, 112); KesarUI.At(_body, 0, 0, 1, 1, 424, 88, side ? 544 : 48, 112);
    }

    void Again() => _again = true;
    public override void Closed() => KesarCredits.Changed -= Again;

    public override void Tick()
    {
        var c = KesarClock.Instance; if (c && _clock) { long m = (long)(c.GameDay * 1440.0); if (m != _minute) { _minute = m; _clock.text = KesarText.DayAndTime(c.GameDay); } }
        if (_again) { _again = false; Rebuild(); return; }
        if (GameInput.KeyPressed(KesarKeys.Get(KesarKeys.Dashboard))) { KesarScreens.Sfx(UISfx.Sound.Back); Close(); return; }
        int by = GameInput.UITabNext.WasPressedThisFrame() ? 1 : GameInput.UITabPrevious.WasPressedThisFrame() ? -1 : 0; if (by == 0) return;
        int i = _sections.FindIndex(s => s.id == _at); Show(_sections[(i + by + _sections.Count) % _sections.Count].id);
    }
}

/// <summary>What Kesar has done for the player so far, worked out from the save's own records every time: nothing is stored, so nothing can disagree.</summary>
public static class KesarAchievements
{
    public struct One { public string title, how, icon; public int have, need; public bool Done => have >= need; }
    public static List<One> From(SaveV2.Jobs j, int jobs)
    {
        j ??= new SaveV2.Jobs(); long earned = j.money?.transactions.Where(t => t.id != null && t.id.StartsWith("pay:")).Sum(t => t.amount) ?? 0; int bought = j.money?.transactions.Count(t => t.from == KesarCredits.Account) ?? 0; int done = j.done.Distinct().Count();
        One A(string t, string h, string i, long have, int need) => new One { title = t, how = h, icon = i, have = (int)Math.Min(have, need), need = need };
        return new List<One> { A("First parcel", "Make one delivery", "bag", done, 1), A("A day's work", "Go home to Ba after your first deliveries", "house", j.finished ? 1 : 0, 1), A("Knows every lane", "Make every delivery there is", "map", done, Math.Max(1, jobs)), A("Honest money", "Earn 150 credits by delivering", "coins", earned, 150), A("Cutting chai", "Buy a tea in Manek Bazaar", "tiffin", bought, 1), A("An hour in the city", "Play for 60 minutes", "clock", (long)(j.playedSeconds / 60), 60) };
    }
    public static void Draw(RectTransform into, SaveV2.Jobs j)
    {
        int n = KesarJobs.Instance ? KesarJobs.Instance.Shipped().Count() : KesarJobs.Load(out _)?.jobs.Length ?? 0; var all = From(j, n); KesarUI.Text(into, "Count", KesarText.T("{0} of {1} done", all.Count(a => a.Done), all.Count), KesarUI.Role.Body);
        foreach (var a in all)
        {
            var b = KesarUI.Box(into, a.title, KesarUI.Panel, a.Done ? KesarUI.Mint : KesarUI.Line); UIKit.Row(b, 22f, new RectOffset(22, 26, 12, 12)); KesarUI.Sprite(b.rectTransform, "Icon", KesarSprites.Get(a.icon), 44).color = new Color(1, 1, 1, a.Done ? 1f : 0.5f); var w = KesarUI.Rect(b.rectTransform, "Words"); UIKit.Column(w, 2f); UIKit.Size(w, flexWidth: 1);
            KesarUI.Text(w, "Title", KesarText.T(a.title), KesarUI.Role.Body, a.Done ? KesarUI.Mint : KesarUI.Ivory); KesarUI.Text(w, "How", KesarText.T(a.how), KesarUI.Role.Small); var t = KesarUI.Text(b.rectTransform, "State", a.Done ? KesarText.T("Done") : $"{a.have} / {a.need}", KesarUI.Role.Body, a.Done ? KesarUI.Mint : KesarUI.Muted); t.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }
}

/// <summary>The achievements from the main menu, read from the saved game.</summary>
public sealed class KesarAchievementsScreen : KesarScreen
{
    public override void Build(RectTransform r)
    {
        var ink = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(ink.rectTransform, 0, 0, 1, 1); ink.raycastTarget = true; KesarUI.Grid(ink.rectTransform, 48); var h = KesarUI.Heading(r, KesarText.T("ACHIEVEMENTS"), ""); KesarUI.At(h.rectTransform, 0, 1, 1, 1, 60, -100, 60, 28);
        var c = KesarUI.Card(r, "List", null, null, 12); KesarUI.At(c, 0.12f, 0, 0.88f, 1, 0, 40, 0, 120); var s = KesarSaveInfo.Read(); if (!s.CanContinue) KesarUI.Text(c, "None", KesarText.T("Start a game first. These are worked out from your saved game."), KesarUI.Role.Body, KesarUI.Amber); KesarAchievements.Draw(c, s.world?.jobs); KesarUI.Gap(c); first = KesarUI.Button(c, "Back", KesarText.T("Back"), Close, true).gameObject;
    }
}

/// <summary>The pages this build has, and an honest line for those whose systems are still being made by their owners.</summary>
public static class KesarDashPages
{
    static string T(string s) => KesarText.T(s);
    public static void Add()
    {
        int n = 0; void Page(string g, string id, string t, string icon, Action<KesarDash, RectTransform, RectTransform> d) => KesarDash.Register(new KesarDashSection { id = id, group = g, title = t, icon = icon, order = n++, draw = d }); void Later(string g, string id, string t, string icon, string why) => KesarDash.Register(new KesarDashSection { id = id, group = g, title = t, icon = icon, order = n++, later = why });
        Page("Now", "overview", "Overview", "screen", Overview); Page("Now", "jobs", "Jobs", "bag", Jobs); Later("Now", "map", "Map", "map", "The map of Kesar is being built. Until then the pin on the screen shows the way to your job."); Later("Now", "activities", "Activities", "ball", "Cricket, food stalls and other things to do are planned.");
        Later("You", "character", "Character", "person", "Your character's looks, skills and needs are not in the game yet."); Later("You", "health", "Health", "heart", "Health, wounds and treatment are being built. You cannot be hurt now."); Page("You", "inventory", "Inventory", "box", Inventory); Later("You", "weapons", "Weapons", "gun", "You carry no weapon. Fighting in Kesar is being built."); Later("You", "clothing", "Clothing", "shirt", "Choosing your clothes is planned.");
        Page("Money", "wallet", "Wallet", "coins", Wallet); Page("Money", "transactions", "Transactions", "page", Transactions); Later("Money", "bills", "Fines & bills", "bill", "Nothing is charged to you yet: no rent, tax or fines."); Page("Owned", "vehicles", "Vehicles", "car", Vehicles); Later("Owned", "properties", "Properties", "house", "You live in the family home in Desai ni Pol. Buying and renting are planned."); Later("Owned", "businesses", "Businesses", "shop", "Running a business is planned."); Later("Owned", "storage", "Storage", "fridge", "Cupboards and fridges you can use are planned for the houses of the city.");
        Later("Law", "crime", "Crime record", "badge", "There is no crime record yet: nothing you do is written down."); Later("Law", "wanted", "Police", "shield", "The police do not look for anyone yet."); Page("Progress", "achievements", "Achievements", "trophy", (d, b, s) => { var c = KesarUI.Card(b, "Achievements", "trophy", T("Achievements"), 10); KesarAchievements.Draw(c, State); }); Page("Progress", "statistics", "Statistics", "chart", Statistics); Later("Progress", "reports", "Reports", "list", "Daily reports come with shops, bills and work.");
        Page("Game", "guide", "How to Play", "book", (d, b, s) => Door(b, "book", "How to Play", "Every chapter, with your own keys in it.", () => new KesarGuideScreen())); Page("Game", "settings", "Settings", "gear", (d, b, s) => Door(b, "gear", "Settings", "Picture, sound, keys, HUD and accessibility.", () => new KesarSettingsScreen()));
    }

    static SaveV2.Jobs State => KesarJobs.Instance ? KesarJobs.Instance.State : new SaveV2.Jobs();
    static void Door(RectTransform b, string icon, string title, string what, Func<KesarScreen> open) { var c = KesarUI.Card(b, title, icon, T(title), 18); KesarUI.Text(c, "What", T(what), KesarUI.Role.Body); KesarUI.Button(c, "Open", T("Open"), () => KesarScreens.Instance.Open(open()), true); }

    static void Overview(KesarDash d, RectTransform b, RectTransform side)
    {
        var row = KesarUI.Rect(b, "Row"); var rl = UIKit.Row(row, 20f, null, TextAnchor.UpperLeft); rl.childForceExpandHeight = true;
        var you = KesarUI.Card(row, "You", "person", T("You"), 10); UIKit.Size(you, width: 380); var pic = KesarUI.Box(you, "Portrait", KesarUI.Ink, KesarUI.Quiet); UIKit.Size(pic, height: 250); KesarUI.Grid(pic.rectTransform); var im = KesarUI.Sprite(pic.rectTransform, "Person", KesarSprites.Get("person"), 200); KesarUI.Pin(im.rectTransform, 0.5f, 0.5f, 0, 0, 200, 200); KesarUI.Corners(pic.rectTransform, KesarUI.Mint, 18, 4); KesarUI.Pair(you, T("Home"), T("Desai ni Pol")); KesarUI.Pair(you, T("Carrying"), Carried());
        var job = KesarUI.Card(row, "Job", "bag", T("Current job"), 12); UIKit.Size(job, flexWidth: 1); JobWords(job); KesarUI.Gap(job); KesarUI.Button(job, "Jobs", T("All jobs"), () => d.Show("jobs"));
        var low = KesarUI.Rect(b, "Low"); UIKit.Row(low, 20f, null, TextAnchor.UpperLeft).childForceExpandHeight = true;
        var m = KesarUI.Card(low, "Money", "coins", T("Money"), 10); UIKit.Size(m, flexWidth: 1, width: 100); KesarUI.Pair(m, T("Balance"), KesarText.Money(KesarCredits.Balance), KesarUI.Mint); KesarUI.Pair(m, T("Earned"), KesarText.Money(KesarJobs.Instance ? KesarJobs.Instance.Earned : 0)); KesarUI.Gap(m); KesarUI.Button(m, "Transactions", T("Transactions"), () => d.Show("transactions"));
        var v = KesarUI.Card(low, "Car", "car", T("Your car"), 10); UIKit.Size(v, flexWidth: 1, width: 100); var car = KesarVehicle.Starter; if (!car) KesarUI.Text(v, "None", T("You have no car."), KesarUI.Role.Body, KesarUI.Muted); else { KesarUI.Pair(v, T("Model"), T(car.Model)); KesarUI.Pair(v, T("Distance"), Far(car.transform.position)); KesarUI.Pair(v, T("Condition"), Condition(car)); } KesarUI.Gap(v); KesarUI.Button(v, "Vehicles", T("Vehicles"), () => d.Show("vehicles"));
        var w = KesarUI.Card(side, "World", "clock", T("Kesar"), 10); if (KesarClock.Instance) KesarUI.Pair(w, T("Day and time"), KesarText.DayAndTime(KesarClock.Instance.GameDay)); KesarUI.Pair(w, T("Place"), KesarDash.Place()); KesarUI.Pair(w, T("Weather"), T(KesarWeather.DisplayName(KesarWeather.Selected)));
        var q = KesarUI.Card(side, "Quick", "play", T("Quick actions"), 10); KesarUI.Button(q, "Save", T("Save now"), () => SaveNow()); KesarUI.Button(q, "Guide", T("How to Play"), () => KesarScreens.Instance.Open(new KesarGuideScreen())); KesarUI.Button(q, "Settings", T("Settings"), () => KesarScreens.Instance.Open(new KesarSettingsScreen()));
    }

    static void SaveNow() { var s = KesarSave.Instance; bool ok = s && s.SaveNow(); KesarScreens.Say(ok ? KesarNotice.Kind.Save : KesarNotice.Kind.Warning, "", ok ? T("Saved") : s ? T(s.Status) : T("Not saving in this run"), 3f, "save"); }
    static string Carried() { var j = KesarJobs.Instance; return j && State.parcel != "" && State.stage == KesarJobs.Carrying ? T("One parcel") : T("Nothing"); }
    static string Far(Vector3 at) { var p = KesarScreens.Instance.Player; return DrivableCar.Driving && KesarVehicle.Starter && DrivableCar.Driving == KesarVehicle.Starter.Car ? T("You are in it") : p ? KesarText.Metres(Vector3.Distance(p.transform.position, at)) : ""; }
    static string Condition(KesarVehicle v) { var c = v.Condition; if (c == null) return T("Unknown"); int hurt = c.parts.Count(x => x > 0.05f); return hurt == 0 ? T("Undamaged") : T("{0} parts damaged").Replace("{0}", hurt.ToString()); }

    static void JobWords(RectTransform c)
    {
        string t = "", l = ""; var j = KesarJobs.Instance; if (j) j.Objective(out t, out l); if (t == "") { KesarUI.Text(c, "None", T("No job now. The city is yours to walk."), KesarUI.Role.Body, KesarUI.Muted); return; }
        KesarUI.Text(c, "Title", T(t), KesarUI.Role.Head, KesarUI.Mint); KesarUI.Text(c, "Line", T(l), KesarUI.Role.Body); if (j.Target() != null) KesarUI.Pair(c, T("On foot"), KesarText.Metres(j.WalkingMetres)); if (j.Current != null && State.stage != KesarJobs.ToHome) KesarUI.Pair(c, T("Pay"), KesarText.Money(j.Current.pay), KesarUI.Mint);
    }

    static void Jobs(KesarDash d, RectTransform b, RectTransform side)
    {
        var now = KesarUI.Card(b, "Now", "bag", T("Current job"), 12); JobWords(now); var hud = KesarScreens.Instance.Hud; string t = "", l = ""; if (KesarJobs.Instance) KesarJobs.Instance.Objective(out t, out l); if (t != "") KesarUI.Button(now, "Track", hud.Tracking ? T("Stop tracking it on the screen") : T("Track it on the screen"), () => { hud.Tracking = !hud.Tracking; hud.Refresh(); d.Show("jobs"); });
        var all = KesarUI.Card(b, "All", "list", T("Deliveries"), 8); if (KesarJobs.Instance) foreach (var j in KesarJobs.Instance.Shipped()) { bool done = State.done.Contains(j.id), cur = State.current == j.id; KesarUI.Pair(all, T(j.title), done ? T("Done") : cur ? T("Now") : KesarText.Money(j.pay), done ? KesarUI.Mint : cur ? KesarUI.Ivory : KesarUI.Muted); }
        var how = KesarUI.Card(side, "How", "info", T("How work goes"), 10); KesarUI.Text(how, "Words", T("One delivery at a time. Nothing runs out of time and nothing fails. The next job comes when this one is paid."), KesarUI.Role.Body);
    }

    static void Inventory(KesarDash d, RectTransform b, RectTransform side)
    {
        var j = KesarJobs.Instance; bool has = j && State.parcel != "" && State.stage == KesarJobs.Carrying && j.Current != null; if (!has) { KesarUI.Empty(b, "box", T("Your hands are empty"), T("A parcel you collect is shown here. Bags, food and other things of your own are not in the game yet.")); return; }
        var c = KesarUI.Card(b, "Hands", "box", T("In your hands"), 14); KesarUI.Text(c, "What", T(j.Current.texts.collect_prompt.Replace("Take ", "")), KesarUI.Role.Head, KesarUI.Mint); KesarUI.Pair(c, T("Goes to"), T(j.Current.dropoff.name)); KesarUI.Pair(c, T("Street"), T(j.Current.dropoff.street));
    }

    static void Wallet(KesarDash d, RectTransform b, RectTransform side)
    {
        var c = KesarUI.Card(b, "Wallet", "coins", T("Wallet"), 14); var t = KesarUI.Text(c, "Balance", KesarText.Money(KesarCredits.Balance), KesarUI.Role.Title, KesarUI.Mint); KesarUI.Pair(c, T("Earned by delivering"), KesarText.Money(KesarJobs.Instance ? KesarJobs.Instance.Earned : 0)); KesarUI.Pair(c, T("Spent"), KesarText.Money(State.money?.transactions.Where(x => x.from == KesarCredits.Account).Sum(x => x.amount) ?? 0)); KesarUI.Button(c, "All", T("Transactions"), () => d.Show("transactions"));
        var n = KesarUI.Card(side, "Note", "info", T("About credits"), 10); KesarUI.Text(n, "Words", T("Credits stand in for money in this prototype. The regional currencies will replace them."), KesarUI.Role.Body);
    }

    static void Transactions(KesarDash d, RectTransform b, RectTransform side)
    {
        var c = KesarUI.Card(b, "List", "page", T("Transactions")); UIKit.Size(c, flexHeight: 1); var l = KesarUI.Scroll(c, "Scroll", 6); UIKit.Size(l.parent.GetComponent<RectTransform>(), flexHeight: 1); var all = State.money?.transactions; if (all == null || all.Count == 0) { KesarUI.Text(l, "None", T("Nothing yet."), KesarUI.Role.Body, KesarUI.Muted); return; }
        for (int i = all.Count - 1; i >= Mathf.Max(0, all.Count - 100); i--) { var t = all[i]; bool got = t.to == KesarCredits.Account; var r = KesarUI.Rect(l, "Row"); UIKit.Row(r, 16f); var day = KesarUI.Text(r, "Day", KesarText.DayAndTime(t.gameDay), KesarUI.Role.Small); day.textWrappingMode = TextWrappingModes.NoWrap; UIKit.Size(day, width: 170); UIKit.Size(KesarUI.Line1(r, "Why", T(string.IsNullOrEmpty(t.reason) ? "Payment" : t.reason), KesarUI.Role.Body), flexWidth: 1); var a = KesarUI.Text(r, "Amount", (got ? "+" : "-") + KesarText.Money(t.amount), KesarUI.Role.Body, got ? KesarUI.Mint : KesarUI.Ivory); a.textWrappingMode = TextWrappingModes.NoWrap; }
    }

    static readonly (string name, string[] parts)[] Zones = { ("Front", new[] { "BumperFront", "Bonnet", "CrumpleFront" }), ("Rear", new[] { "BumperRear", "Boot", "CrumpleRear" }), ("Left side", new[] { "FenderFL", "FenderRL", "DoorFL", "DoorRL", "MirrorL" }), ("Right side", new[] { "FenderFR", "FenderRR", "DoorFR", "DoorRR", "MirrorR" }), ("Glass", new[] { "Windscreen", "RearWindow", "SideGlass" }), ("Lights", new[] { "HeadlightL", "HeadlightR", "TaillightL", "TaillightR" }), ("Wheels and tyres", new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR", "TyreFL", "TyreFR", "TyreRL", "TyreRR" }), ("Suspension and steering", new[] { "SuspensionFL", "SuspensionFR", "SuspensionRL", "SuspensionRR", "Steering" }), ("Engine", new[] { "Engine", "Radiator" }), ("Cabin and roof", new[] { "Cabin", "Roof" }) };
    static void Vehicles(KesarDash d, RectTransform b, RectTransform side)
    {
        var v = KesarVehicle.Starter; if (!v) { KesarUI.Empty(b, "car", T("No car"), T("You have no car now.")); return; } var c = KesarUI.Card(b, "Car", "car", T(v.Model), 12); KesarUI.Pair(c, T("Owner"), v.Owner == KesarEntity.Player ? T("You") : T("Someone else")); var at = WorldStreamer.ToTrue(v.transform.position); KesarUI.Pair(c, T("Where"), KesarSaveInfo.PlaceName(new Vector2(at.x, at.z))); KesarUI.Pair(c, T("Distance"), Far(v.transform.position)); KesarUI.Pair(c, T("Condition"), Condition(v));
        var p = KesarUI.Card(b, "Parts", "gear", T("Condition of its parts"), 8); var s = v.Condition;
        foreach (var (name, parts) in Zones) { float worst = 0f; if (s != null) foreach (var n in parts) worst = Mathf.Max(worst, s[(VehicleDamage.Part)Enum.Parse(typeof(VehicleDamage.Part), n)]); var r = KesarUI.Rect(p, name); UIKit.Row(r, 16f); UIKit.Size(KesarUI.Line1(r, "Name", T(name), KesarUI.Role.Body), width: 340); var col = worst < 0.05f ? KesarUI.Mint : worst < 0.5f ? KesarUI.Amber : KesarUI.Alarm; var bar = KesarUI.Bar(r, "Bar", col); bar.Set(1f - worst); var w = KesarUI.Text(r, "Left", Mathf.RoundToInt((1f - worst) * 100) + "%", KesarUI.Role.Body, col); w.alignment = TextAlignmentOptions.Right; UIKit.Size(w, width: 90); }
        var k = KesarUI.Card(side, "Keys", "key", T("Driving"), 8); foreach (var (f, w) in new[] { ("altForward", "Accelerate"), ("altBack", "Brake, reverse"), ("jump", "Handbrake"), ("carView", "Change view"), ("horn", "Horn"), ("interact", "Get in and out") }) KesarUI.Pair(k, T(w), KesarKeys.Label(f)); var n2 = KesarUI.Card(side, "Note", "info", T("Not in the game yet"), 8); KesarUI.Text(n2, "Words", T("Repairs, fuel and buying another car are planned."), KesarUI.Role.Body);
    }

    static void Statistics(KesarDash d, RectTransform b, RectTransform side)
    {
        var c = KesarUI.Card(b, "Statistics", "chart", T("Statistics"), 12); var j = KesarJobs.Instance; KesarUI.Pair(c, T("Time played"), KesarText.Played(State.playedSeconds)); if (KesarClock.Instance) KesarUI.Pair(c, T("Days in Kesar"), KesarClock.Instance.DayNumber.ToString()); KesarUI.Pair(c, T("Deliveries"), State.done.Count.ToString()); KesarUI.Pair(c, T("Earned"), KesarText.Money(j ? j.Earned : 0)); KesarUI.Pair(c, T("Cutting chai"), (j ? j.Bought : 0).ToString());
        if (KesarVehicle.Starter && KesarVehicle.Starter.Damage) KesarUI.Pair(c, T("Car bumps since the game started"), KesarVehicle.Starter.Damage.Blows.ToString()); if (KesarBuildings.Instance) KesarUI.Pair(c, T("Doors used"), KesarBuildings.Instance.UsedDoors().Count.ToString()); KesarUI.Text(c, "Note", T("Only what the game really records is counted here."), KesarUI.Role.Small);
    }
}
