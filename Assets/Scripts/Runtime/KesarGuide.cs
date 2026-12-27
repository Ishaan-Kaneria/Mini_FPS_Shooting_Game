using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// How to Play: the chapters as data. A <c>{key:interact}</c> in the words becomes the player's own key for it. A chapter whose system is not in the
/// game yet says so in <see cref="Chapter.later"/>, and nothing it describes is written as if it could be done now.
/// </summary>
public static class KesarGuide
{
    public sealed class Chapter { public string id, group, icon, title, text; public bool later; }
    static Chapter C(string group, string icon, string title, string text, bool later = false) => new Chapter { id = title.ToLowerInvariant().Replace(' ', '-'), group = group, icon = icon, title = title, text = text, later = later };

    public static readonly Chapter[] All =
    {
        C("Start", "house", "Your first day", "You wake at home in Desai ni Pol at 08:00 on day 1. Patel-bhai at the kirana in Manek Bazaar needs a delivery helper.\n\nThe pin on the screen shows where to go. The number under it is the way on foot, along the streets.\n\nCollect a parcel, carry it to its house, and you are paid at the door. After the first three deliveries you can go home and tell Ba about your day."),
        C("Start", "run", "Moving around", "{key:altForward} {key:altLeft} {key:altBack} {key:altRight} walk. {key:sprintKey} runs, and by itself it runs forward. {key:jump} jumps. {key:altCrouch} crouches.\n\nTap {key:altForward} twice to keep walking without holding a key. Tap {key:altBack} to stop. You can turn this off in the settings.\n\nRunning does not tire you yet."),
        C("Start", "eye", "Looking around", "The mouse or the touchpad looks around. The arrow keys look too, which helps when a held key stops your touchpad.\n\nLook speed, arrow key speed and inverted up and down are in Settings, Keyboard & mouse."),
        C("Start", "key", "Using things", "Look at something close and a panel says what you can do. {key:interact} does it. One press does one thing.\n\nIf something cannot be used, the panel gives the reason, for example a locked door."),
        C("Start", "list", "The dashboard", "{key:ui.dashboard} opens and closes the dashboard: your job, your money, your car and your progress.\n\nYou cannot move while it is open, and the streets stand still, but the day goes on. Only the pause (Esc) stops the clock."),
        C("Work and money", "bag", "Jobs", "The job card at the top left shows the job you are on. {key:ui.mission} folds it.\n\nThere is one job at a time. Collect the parcel at the shop, then follow the pin to the house. Nothing runs out of time and nothing fails.\n\nPay is given when the delivery is saved, so it cannot be lost."),
        C("Work and money", "coins", "Money", "You are paid in credits for now. They are a stand-in for the prototype, and regional currencies will replace them.\n\nEvery payment is listed under Transactions in the dashboard."),
        C("Work and money", "shop", "Shops", "Manek Bazaar has the shops where parcels are collected, and a tea stall that sells cutting chai.\n\nFull shopping with a basket and a till is not in the city yet.", true),
        C("Work and money", "bill", "Bills and tax", "Bills, rent and tax are planned. Nothing is charged to you now.", true),
        C("The city", "map", "Finding your way", "The pin marks where your job is. At the edge of the screen it becomes an arrow, pointing the way to turn.\n\nThe map, the small map and routes are being built.", false),
        C("The city", "house", "Doors and houses", "{key:interact} opens and closes doors, gates and shutters. A door you leave open stays open, also after you quit.\n\nSome doors are locked and say so."),
        C("The city", "people", "People", "People walk the streets. They step out of your way, and out of the way of a car when they can.\n\nTalking to them is not in the game yet."),
        C("The city", "clock", "Time and weather", "A full day takes 60 real minutes unless you change it in Settings, Gameplay. The sun, the moon and the weather follow the clock.\n\nThe pause and closing the game stop the clock. You come back at the same minute."),
        C("Driving", "car", "Driving", "Stand beside your car and press {key:interact} to get in. {key:altForward} drives, {key:altBack} brakes and then reverses, {key:altLeft} and {key:altRight} steer. {key:jump} is the handbrake.\n\n{key:carView} changes between the seat and the outside view. {key:horn} sounds the horn, and people ahead hear it. {key:interact} gets you out."),
        C("Driving", "warning", "Damage to your car", "Hitting things dents the car, part by part. The Vehicles page in the dashboard shows the state of its parts.\n\nThe damage is saved with the car."),
        C("Driving", "shield", "Road rules", "Each street has a speed limit. It is shown under your speed while you drive.\n\nNobody fines you yet.", false),
        C("Not in the game yet", "heart", "Health and injury", "Health, wounds and treatment are being built. You cannot be hurt now.", true),
        C("Not in the game yet", "fist", "Fighting", "Fists and weapons are being built for Kesar. You carry none now.", true),
        C("Not in the game yet", "badge", "Crime and police", "The police station stands in the city. Wanted levels, witnesses, fines and arrest are planned.", true),
        C("Not in the game yet", "building", "Homes and business", "Buying a home and running a business are planned.", true),
        C("Not in the game yet", "people", "Playing together", "Private play online with friends is planned.", true),
        C("Your game", "disk", "Saving", "The game saves by itself every minute, soon after a door or a payment, when you pause and when you quit. The pause screen shows how the last save went.\n\nIf a save is damaged, Kesar uses the one before it and tells you.\n\nThere is one saved game. A new game moves the old one to a backups folder first."),
        C("Your game", "gear", "Making it comfortable", "Settings has text size, a plain font, high contrast, reduced motion, HUD size and every key.\n\nIf the picture is slow, choose the Low preset under Graphics. If the laptop gets hot, keep the frame limit at 30."),
    };

    static readonly Regex Key = new Regex(@"\{key:([^}]+)\}");
    /// <summary>The words with the player's present keys in them.</summary>
    public static string Words(Chapter c) => Key.Replace(KesarText.T(c.text), m => $"<color={KesarUI.Hex(KesarUI.Mint)}>[{KesarKeys.Label(m.Groups[1].Value)}]</color>");
    /// <summary>Every key named in the chapters exists (the quick tests).</summary>
    public static IEnumerable<string> KeysNamed() => All.SelectMany(c => Key.Matches(c.text).Cast<Match>().Select(m => m.Groups[1].Value)).Distinct();
}

public sealed class KesarGuideScreen : KesarScreen
{
    int _at; string _search = ""; RectTransform _page, _list;
    public override void Build(RectTransform r)
    {
        var ink = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(ink.rectTransform, 0, 0, 1, 1); ink.raycastTarget = true; KesarUI.Grid(ink.rectTransform, 48); var h = KesarUI.Heading(r, KesarText.T("HOW TO"), KesarText.T("PLAY")); KesarUI.At(h.rectTransform, 0, 1, 1, 1, 60, -100, 60, 28);
        var nav = KesarUI.Card(r, "Chapters", null, null); KesarUI.At(nav, 0, 0, 0, 1, 60, 96, -560, 120); nav.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 6, 10, 10); _list = KesarUI.Scroll(nav, "Scroll", 2); UIKit.Size(_list.parent.GetComponent<RectTransform>(), flexWidth: 1, flexHeight: 1); string g = null;
        for (int i = 0; i < KesarGuide.All.Length; i++) { var c = KesarGuide.All[i]; int k = i; if (c.group != g) { g = c.group; var t = KesarUI.Text(_list, "Group", KesarText.T(g).ToUpperInvariant(), KesarUI.Role.Head, KesarUI.Mint); t.fontSize = 20; } var b = KesarUI.NavRow(_list, c.id, c.icon, KesarText.T(c.title), "", () => Show(k), false, 50); b.GetComponent<KesarSelect>().chosen = () => Show(k); if (i == _at) first = b.gameObject; }
        _page = KesarUI.Card(r, "Page", null, null, 18); KesarUI.At(_page, 0, 0, 1, 1, 584, 96, 60, 120); _page.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(48, 48, 36, 30); Show(_at);
        var hints = KesarUI.Hints(r, ("Arrows", KesarText.T("Choose a chapter")), (InputPrompts.Back, KesarText.T("Back"))); KesarUI.At(hints, 0, 0, 1, 0, 60, 24, 60, -80);
    }
    void Show(int i)
    {
        if (i == _at && _page.childCount > 0) return; _at = i; var c = KesarGuide.All[i]; KesarUI.Clear(_page); KesarUI.Section(_page, "Head", c.icon, KesarText.T(c.title)); if (c.later) KesarUI.Text(_page, "Later", KesarText.T("Not playable yet, or only in part"), KesarUI.Role.Body, KesarUI.Amber);
        KesarUI.Text(_page, "Words", KesarGuide.Words(c), KesarUI.Role.Body).lineSpacing = 14f; KesarUI.Gap(_page); KesarUI.Text(_page, "Count", KesarText.T("Chapter {0} of {1}", i + 1, KesarGuide.All.Length), KesarUI.Role.Small);
    }
}

/// <summary>What Kesar is, and whose work is in it, from the project's licence records (LICENSES.md, THIRD_PARTY_NOTICES.md).</summary>
public sealed class KesarAboutScreen : KesarScreen
{
    static readonly (string what, string who)[] Owed =
    {
        ("Game, story, city and buildings", "Ishaan Kaneria"), ("Engine", "Unity 6"), ("People: bodies, clothes, hair", "MakeHuman and its community assets, made with MPFB for Blender"),
        ("Sounds and music", "Freesound contributors, CC0"), ("Models, textures and skies", "Poly Haven, CC0"), ("Hand-made cars", "Unity Asset Store packs, used under its licence"), ("Industrial models", "RPG/FPS Game Assets, Industrial Set, Unity Asset Store"),
        ("Pixel fonts", "Silkscreen and Pixelify Sans, SIL Open Font License"), ("Interface pictures and icons", "Drawn for Kesar"),
    };
    public override void Build(RectTransform r)
    {
        var ink = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(ink.rectTransform, 0, 0, 1, 1); ink.raycastTarget = true; KesarUI.Grid(ink.rectTransform, 48); var h = KesarUI.Heading(r, KesarText.T("ABOUT"), "KESAR"); KesarUI.At(h.rectTransform, 0, 1, 1, 1, 60, -100, 60, 28);
        var a = KesarUI.Card(r, "About", "info", KesarText.T("The game"), 14); KesarUI.At(a, 0, 0, 0.4f, 1, 60, 96, 0, 120); KesarUI.Text(a, "Words", KesarText.T("Kesar is an old walled city in the Vara Basin, around the year 2300. You live there: you work, drive, and come home.\n\nThis is a prototype. Much of what is planned is not in it yet, and the game says so where that matters."), KesarUI.Role.Body); KesarUI.Pair(a, KesarText.T("Version"), Application.version);
        KesarUI.Text(a, "Private", KesarText.T("Kesar plays offline. It sends nothing about you anywhere."), KesarUI.Role.Small); KesarUI.Gap(a); first = KesarUI.Button(a, "Back", KesarText.T("Back"), Close, true).gameObject;
        var c = KesarUI.Card(r, "Thanks", "heart", KesarText.T("Acknowledgements"), 14); KesarUI.At(c, 0.4f, 0, 1, 1, 24, 96, 60, 120); foreach (var (what, who) in Owed) { var row = KesarUI.Rect(c, "Row"); UIKit.Row(row, 20f, null, TextAnchor.UpperLeft); UIKit.Size(KesarUI.Text(row, "What", KesarText.T(what), KesarUI.Role.Body, KesarUI.Muted), width: 380); UIKit.Size(KesarUI.Text(row, "Who", who, KesarUI.Role.Body), flexWidth: 1, width: 100); }
    }
}
