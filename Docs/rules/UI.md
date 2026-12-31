# Rules: UI

Read before changing anything under UIKit, menus, HUD, touch layout or Settings.
Moved verbatim from CLAUDE.md on 2026-12-06 (CLAUDE.md keeps a pointer and the core rule). The history
behind each rule is in `Docs/DESIGN_NOTES.md` under the section named in the rule.

- UI is built in C# (`UIKit`, builders), never prefabs/UXML. Build buttons with
  `FPSKitMenuBuilder.MakeButton` / `UIKit`; everything else `raycastTarget = false`.
- A panel's component lives on its parent and toggles a child (else `Awake` hides it forever).
- Runtime-built views: `Awake`/`OnEnable` run inside `AddComponent`, before parts are assigned.
  Subscribe at the end of the build; kit controls that listen to children expose an idempotent
  `Wire()`.
- Never write `anchoredPosition` on a grid child (animate `localScale`). Grids go through `UIGrid`.
  Lay out in fractions of measured boxes, not pixels. TMP has no `</alpha>`.
- Text joins go through `UIText` (`Separator`, `Row`, `KeyLabel`); coins through `Wallet.Format`.
- Devices: `DeviceProfile` = reach + form + orientation. The only screen read is
  `TouchMetrics.ScreenDpi` (WebGL uses `WebDevice.FramebufferDpi`). A handset gets its own
  layout (`ApplyFormLayout`), not a scaled desktop. Landscape-only everywhere. Touch sizes are in
  millimetres (`TouchProfile.asset`). Measure canvas scale on the first frame, not in `Start`.
- Show controls/instructions only for equipment the player actually has.
- `UITheme.asset` field initialisers are the spec; flat, matte, one amber accent plus six arena
  signal colours. New icons need `FPSKitBatch.ImportUiKit`.
- No developer logs on the player's screen (WebGL page only with `?debug`).
- Text fields on touch use the game's own keyboard (`OnScreenKeyboard.Attach`), never the
  OS one; desktop types into the field. Keys are not Selectables (they would steal focus).
- UI sound goes through `UISfx` (clips on `UITheme`, filled by `ImportUiKit`); kit buttons get
  a `UIButtonSound` automatically, so set a voice with `UIButtonSound.On`, never `AddComponent`.
- Only the top `OverlayPanel` answers Back. One-line kit texts hold their line height
  (`UITextFloor`), so size card cells with `UIGrid.ContentHeight`, not an aspect alone.
- Level select is choose-then-play: tiles choose, the `LevelDetail` pane has PLAY.
  Hover never changes the pane, and the grid/pane split is fixed flex (content-sized widths
  made the screen shake).
- Corners are slightly rounded (`UITheme.cornerRadius`, `FlatRect.cornerRadius`; 0 = square for
  full-screen sheets, bars across the screen and tabs; 999 = pill). Short choices (2-4) in
  Settings are `UISegmented`; longer lists keep `UIChoice` arrows.
