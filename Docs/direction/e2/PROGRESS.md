# Lane E2 (economy): progress

Owner: lane E2 (helper of the rules keeper), worktree `lane-e2-economy`, branch `lane/e2-economy`. Brief: Ishaan
2026-12-24, implement the approved ECON-005..008 architecture. **Several currencies, not just several balances in one.**
Only Kesar's currency is active. Isolated from the demo wallet (`KesarCredits`, ECON-004) and the main game's coins
(`Wallet`) until M5. Nothing here resets his credits or changes a save.

## Done (2026-12-24)

| File | What |
|---|---|
| `Assets/Scripts/Runtime/KesarMoneyMath.cs` | Integer money maths: checked add/sub/mul, floor and ceiling division in BigInteger, exchange rounded down (received) and rounded up (paid for a fixed target), integer display formatting, the fixed hash (SplitMix64 + FNV-1a). |
| `Assets/Scripts/Runtime/KesarCurrency.cs` | `KesarCurrencyDef` / `KesarRegionDef` / `KesarCurrencyDoc` (data), `KesarCurrencyTable` (validation, active set, `LocalCurrency(region)`, `Format`), `KesarPrice` (currency + long minor units). |
| `Assets/Scripts/Runtime/KesarMoneyLedger.cs` | State (`KesarMoneyState`: holders, balances per holder and currency, the append-only log, rates, history), the ledger: all-or-nothing legs, lazily built id index, refund totals, `Audit()`. |
| `Assets/Scripts/Runtime/KesarMoneyRates.cs` | `KesarRateBook`: the bounded, mean-reverting, seeded walk per simulation interval of the world clock. |
| `Assets/Scripts/Runtime/KesarMoney.cs` | The service: `OpenHolder`, `Purchase`, `Pay`, `Transfer`, `Quote`, `QuoteForTarget`, `Exchange`, `Refund`, `ImportPaidId`, `AdvanceRates`, `Audit`; result codes; host authority. |
| `Assets/Scripts/Runtime/KesarWalletV2.cs` | Read view of one holder's balances in every currency. |
| `Assets/Scripts/Runtime/KesarMoneyRuntime.cs` | Engine adapter: loads the data, reads ECON-005 `active_currencies`, `NetSession.IsAuthority`, `KesarClock`. Called by nothing yet. |
| `Assets/Resources/KesarCurrencies.json` | Kesar (active) and two configured, inactive placeholder currencies. **Every name, symbol and number is a placeholder** (`provisional: true`). |
| `Assets/Scripts/Editor/FPSKitKesarMoneyChecks.cs` | The pure core checks (65), runnable outside Unity. |
| `Assets/Scripts/Editor/FPSKitKesarMoney.cs` | `FPSKitKesarMoney.Verify()`: core checks + data/rule load, JsonUtility save round trip, runtime adapter, isolation scan. Writes `Build/Kesar/kesar-money.txt`. |
| `Docs/direction/e2/INTERFACE.md` | The price and payment interface for lane E1. |

Local evidence (laptop, no Unity): `quick-compile.sh --editor` runtime 0 errors, editor 0 errors;
`check-game-rules.py` passes; the 65 core checks compiled with the system .NET outside Unity: **65 passed, 0 failed,
about 0.9 s**. Mutation spot checks: rounding up instead of down, removing the repeated-id check, removing the overdraft
check, removing the active-currency check and removing the clamp each make checks fail.

## Design in one page

- **Amounts** are `long` whole minor units. **Rates** are `long` reference micro-units per minor unit (an internal
  yardstick, never shown). Spreads and bounds are integer basis points. Products go through `BigInteger`; a result
  that does not fit a `long` is refused. No float or double touches money (the isolation scan checks for `float`).
- **Currencies are data** (`KesarCurrencies.json`): id, name, symbol, digits, region, base rate, spread, bounds,
  volatility, reversion, balance and transaction limits. **Active** = the rule parameter ECON-005 `active_currencies`
  (today `["kesar"]`). An inactive currency is configured and refused by every operation (`InactiveCurrency`).
- **Holders** (personal, business, issuer) each hold **one balance per currency** (ECON-006). Personal and business
  never go below zero; issuers (`economy:<region>` for wages and fines, `exchange:<region>` for the desk) may, which is
  where money enters and leaves. Every transaction's legs sum to zero in each currency, so the whole ledger sums to zero
  in each currency at all times (`Audit` proves it from the log).
- **Operations**: authority, then a repeated id (the stored result, or `IdConflict` when the content differs), then
  validate, then apply all or nothing, then the `Applied` event. Purchase keeps ECON-004's order (refuse if short,
  charge, grant only on a new success). Shops, wages and fines use the region's local currency (`WrongRegionCurrency`
  otherwise). Exchange is one transaction of four legs. Refunds go back in the original currency, never total more than
  the original. A refused attempt does not use up its id.
- **Exchange** rounds toward the house: received rounded down, paid for a fixed target rounded up, one rounding at the
  end; output zero is refused and nothing is taken. Quotes are valid only in their rate interval (`RateChanged`).
- **Rates** (ECON-007): one step per interval `floor(gameDay / rateIntervalGameDays)` of `KesarClock` (TIME-001),
  never per frame; integer mean-reverting walk with seeded noise from the world seed (`SaveV2.Meta.seed`), clamped to
  the bounds. Same seed, same rates, however the steps are split; never backwards; a stopped clock (closed, TIME-004;
  paused, TIME-005) moves nothing; only the authority steps; long catch-ups are spread over calls.
- **Host authority**: `KesarMoney` takes `Func<bool> isAuthority` (the adapter passes `NetSession.IsAuthority`). A
  client sends intents; the host applies them under `KesarMoney.ClientTxId(clientId, requestId)`.

### Why no round trip gains

Each leg returns `floor(x * a / b)` with `a/b` the exact rate after spreads, so each leg is at or below its exact value.
At one set of rates the product of the exact factors around any loop is at most 1 (exactly 1 only with no spread), so
the loop ends at or below its start. Across one rate step: write the relative moves as `dA`, `dB`. The round-trip factor
is at most `(1 + dB) / (1 - dA) * (1 - sA)(1 - sB) / ((1 + sA)(1 + sB))`. If `dA <= sA` and `dB <= sB` this is at most
`(1 - sB) / (1 + sA) <= 1`. So the data check refuses any currency whose largest step (`volatility + largest pull + 1`)
exceeds its spread. Across **many** steps a slow trend can still pay within the bounds: that is Ishaan's decision
(audit decision 9), not a rounding question.

## In progress / next (no Studio needed)

- Nothing blocking. Possible extras while waiting: exchange-board history view data, an NPC-holder sketch for
  ECON-001..003 (later), a `KesarCredits` wrapper patch for M5 (written, not applied, lane A owns that file).

## Ready for Studio (one focused batch with other lanes)

**Lane A, add this line to `FPSKitBatch.cs`** (next to `VerifyKesarSave`):

```csharp
        /// <summary>Lane E2: the regional economy core (ECON-005..008), headless, seconds long. Report Build/Kesar/kesar-money.txt.</summary>
        public static void VerifyKesarMoney() => Exit(FPSKitKesarMoney.Verify());
```

Studio steps (after the lane E2 files are merged into the candidate):

1. `CompileCheck` — PASS: no errors.
2. `FPSKitBatch.VerifyKesarMoney` (no scene, no play mode, no graphics; under a minute) — PASS: exit 0 and the last
   line of `Build/Kesar/kesar-money.txt` reads `N passed, 0 failed` with N >= 72 (65 core + 7 engine). Specifically:
   - `PASS 100.00 A -> B with 50 bp spreads gives 396.01 B` and the 98.01 A return (rounding both ways);
   - every `spread ... none ends above its start` line (conservation), and the 5,000-operation audit `clean`;
   - the negatives and overdraft lines, the duplicate-payment lines, the offline-rate lines (bounds, reproducible,
     clock-only, authority-only), `game data: 'placeholder.b' is refused in Kesar`;
   - `after a JsonUtility save and reload the same rates and interval are back`;
   - `the 9 new money files never touch Wallet, KesarCredits or PlayerPrefs and use no float (clean)`.
3. Regression guard for isolation: the existing `VerifyKesarSave` and `VerifyWorldFlow` still pass unchanged (nothing
   calls the new code, so any change there is a merge problem, not this lane).

## Save-schema proposal (for Ishaan, before M5 integration; not built)

Nothing is saved today: the service runs in memory only. For M5:

1. **Where:** a `money` block (`KesarMoneyState`, JSON as in the round-trip check) inside the existing world `ledger`
   section of Save v2 (`SaveV2.cs`, always written). No new top-level section, because `SaveV2.Apply` ignores unknown
   section names. **`SaveMigration.Version` is never touched.**
2. **Per-section versions:** raise only `ledger` to 2 (today one global `SectionVersion = 1`), so an older build opens a
   multi-currency save read-only instead of dropping the new fields when it writes.
3. **Repair group:** `ledger`, `jobs` and `shops/*` are restored together from the same previous save when one is
   damaged; each carries the ledger's `nextSeq` so a mismatch is detected and refused, never mixed. This is a
   `SaveV2.Durable` change with its own kill and damage tests on isolated data first.
4. **World seed** for the rates: `SaveV2.Meta.seed` (already saved). **Clock**: `Meta.gameDay` (already saved).
5. Owner of those files is lane A / the save owner; lane E2 supplies the patch when approved.

## M5 migration plan (prepared, not run)

ECON-004 r3 and ECON-008: demo credits are retired with **no conversion value**; every balance starts at zero.

1. **Backup first:** copy every Kesar save folder (`KesarSave` world files, the jobs section) to
   `Build/backups/kesar-econ-<date>/` and verify the copy byte for byte. The main game's saves, `Wallet` coins
   (PlayerPrefs) and unrelated progress are not read or written. No `PlayerPrefs.DeleteAll`, no version raise.
2. In one save write, guarded by a marker transaction `migrate:econ004-retired:v1` (applied once; a second run is a
   no-op): open `char:<local character>` with zero in every currency (ECON-008), and import every paid id of the old
   `jobs.money` ledger (`start`, `pay:*`, `buy:*`) with `ImportPaidId`, so a job paid in credits is never paid again.
3. `jobs.money` is kept read-only as history; nothing is deleted. Rollback = restore the backup folder.
4. `KesarCredits` becomes a thin wrapper over `KesarMoney` (lane A's file; patch supplied at M5) so `KesarJobs` keeps
   its calls; ECON-004 is retired in the same change by the keeper.
5. Tested on isolated data first: interrupted write at every step, migration twice, rollback, then once on a copy of his
   real Kesar save. Only after his approval on the real one.

## Rule requests (for the keeper; the catalogue is not edited here)

1. **ECON-005 / ECON-007 parameters**: move the currency numbers (base rate, spread, bounds, volatility, reversion,
   digits, limits, rate interval) into rule parameters once Ishaan chooses them, or approve
   `Resources/KesarCurrencies.json` as the data home (as `KesarWeather.json` is for atmosphere). Today they are lane data
   marked provisional.
2. **ECON-007**: record the derived constraint "a currency's largest step never exceeds its spread" (no gain across one
   step), and Ishaan's answer on multi-step trends (audit decision 9).
3. **ECON-007 interval**: approve one interval per game day (proposal), or another.
4. **ECON-004**: revision naming `KesarMoney` as the new owner at M5 (RULE_CONFLICTS 7), retired in the same change.
5. **RuleParams**: a `Texts(rule, name)` reader for json lists of strings (ECON-005 `active_currencies` is read here
   by parsing the generated file directly, because `RuleParams` only reads lists of numbers).
6. **Region ids**: an approved list of economic region ids (the data uses `kesar` and two placeholders).

## Risks

- **Placeholder numbers mistaken for decisions.** Mitigation: `provisional: true` on every currency, checked by the
  verify; nothing shown in the game.
- **Two money owners at M5** (KesarCredits and KesarMoney). Mitigation: the wrapper patch and ECON-004's retirement in
  one change.
- **Multi-step trends** can let a patient player profit within the bounds; only his decision closes it (cap the bounds,
  raise the spread, or a daily exchange limit).
- **Save repair mixing** once money leaves the jobs section: the repair group above.
- **JsonUtility limits**: enums save as ints (never renumber `KesarAccountKind` / `KesarTxKind`; append only).
- **Log growth**: the transaction list grows without bound; M5 needs a compaction rule (checkpoint balances plus the
  recent ids) before long play. Not needed for the demo.

## Keeper, 2026-12-24 (finishing inline after the helper stopped)
Compiled as a whole: runtime and editor 0 errors (quick-compile), rules check passes, metas present. Reviewed against the brief: nothing
missing for the first Studio check. State: written, compiled; not Studio-tested; not playable (nothing calls it until M5); not approved.
The save-schema block and the M5 migration above wait for Ishaan's approval. Lane E1's price hook uses INTERFACE.md (E1 PROGRESS.md).
