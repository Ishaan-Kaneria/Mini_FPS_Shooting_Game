# Kesar dashboard: what each panel reads (audit, 2026-12-11)

His brief (2026-12-11): the dashboard shows what the player wants to know, from **real data**; where a system is
still planned, the panel says so honestly. Style: `Docs/rules/UI.md` "Kesar UI style". Code: `KesarUI`,
`KesarSprites`, `KesarDashboard` (review build: the kirana prototype, `KiranaProtoGame` + `ShopLedger`).

The review build runs on the **shop ledger profile** (`ShopLedger`, one JSON per test profile, isolated from the
real save). The open world (desert districts, M1.5 co-op) still has its own wallet and session; wiring the dashboard
there is the roll-out step, after his review.

| Panel / field | Review build source (real) | Open-world source today | Status |
|---|---|---|---|
| Active player / profile | `ShopLedger.D.profileName` (`-kpName`, else the profile folder) | `PlayerProfile.Name` (PlayerPrefs) | Real |
| Single player / multiplayer | single player, offline (the prototype has no network) | `NetSession` (solo loopback host or co-op) | Real in world; review shows single |
| Whose profile (multiplayer) | header "Profile: name"; each profile is its own file | co-op: `CoopWorld` keeps the host's world; per-player ledgers not built | **Planned** for co-op |
| Current job | none | none | **Planned**: "jobs are not in this build" |
| Wallet: cash, bank, currency | `ShopLedger.D.cash` / `card`, country currency | `Wallet` (coins) + `GameDirector.CoinsEarned` (carried) | Real (two models: to merge, `Docs/ECONOMY.md`) |
| Outstanding bills | ledger lines InShop + Exited, per shop | none | Real (review) |
| Bill detail: shop, items, tax, balance | ledger lines, receipts, country tax | none | Real (review) |
| Crime summary | `ActiveOffences` (unpaid-shop, derived) + `incidents` (household theft) | `WantedLevel` (stars, not saved) | Real; the two kinds stay separate |
| Crime entry detail | relates to the shop bills / the stolen item and where it is now | none | Real (review) |
| Current location | `KiranaProtoGame.PlaceName` (shop volumes, the home floor) | `WorldSession.DistrictLabel` | Real (coarse) |
| World map | not built for Kesar; the view lists this build's places | `Minimap` (level HUD map, not a world map) | **Planned** |
| Inventory (bag) | `ShopLedger.Bag()`: items with no storage location | none | Real |
| Item record: status, source shop, receipt | `Owned.status`, `shopId`, line's `receiptId`, `owner` | none | Real |
| Home storage | `ShopLedger.D.storage` + `Owned.location` | none | Real |
| Door state + time of last change | `openDoors` + `doorLog` (in-game minutes) | none | Real; the game clock is the prototype's (1 s = 1 min) |
| Spoilage, electricity billing | none | none | **Future** (his brief) |

Rule for later panels: never show a number the game does not keep. A missing system gets a plain "not in this build"
line in muted text.
