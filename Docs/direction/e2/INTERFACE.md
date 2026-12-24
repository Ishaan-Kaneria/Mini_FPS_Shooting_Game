# Lane E2: the price and payment interface (for lane E1 and later callers)

Status: published 2026-12-24 (lane E2, economy). Experimental and isolated: nothing in the game calls it until M5
integration. Today's demo money stays `KesarCredits` (ECON-004) and the main game's coins stay `Wallet`; neither is
touched or read by this code. Names, symbols and rates in `Resources/KesarCurrencies.json` are placeholders until
Ishaan approves them (ECON-005, ECON-007).

## Rules this follows

ECON-005 (currencies in data, the local currency is the region's, only Kesar's active), ECON-006 (several currencies
held at once, travel never converts, only an explicit exchange does), ECON-007 (bounded, reproducible rates on the world
clock, no round trip gains), ECON-008 (everyone starts at zero), ECON-004's order (refuse if short, then charge, then
grant), TIME-001/004 (one clock; nothing moves while closed). Only the authority (`NetSession.IsAuthority`) moves money.

## Types

| Type | What |
|---|---|
| `KesarPrice` (struct) | `currency` id + `minor` (long, whole minor units). Never a float. `KesarPrice.TrySum(a, b, out sum)` is checked; different currencies do not add. |
| `KesarMoney` | The one owner of the new money (one instance per world). Every operation returns a `KesarMoneyResult`. |
| `KesarMoneyResult` | `Ok` (true for `Code.Ok` and `Code.Repeated`), `Code`, `Repeated`, `Tx` (the stored transaction), `Message`. |
| `KesarWalletV2` | A read view of one holder: `Balance(currency)`, `Balances()` (every currency held), `CanAfford(price)`. |
| `KesarCurrencyTable` | `Get(id)`, `IsActive(id)`, `LocalCurrency(regionId)` (null if the region's currency is inactive), `Format(price)`. |

## Calls E1 makes

```csharp
KesarMoney m = KesarMoneyRuntime.Service;                       // until M5: an in-memory instance, not saved
string buyer  = KesarWalletV2.HolderFor(characterId);           // "char:<id>", opened once: m.OpenHolder(buyer, characterId, KesarAccountKind.Personal)
string seller = "shop:" + placementId;                          // m.OpenHolder(seller, placementId, KesarAccountKind.Business)

// a price is data on the item or the shelf (E1's json), in the region's local currency
string cur = m.Currencies.LocalCurrency(regionId);              // null: no active currency here, nothing can be sold
var price = new KesarPrice(cur, 2500);                          // 25.00 with 2 digits (digits come from the data)
string label = m.Currencies.Format(price);                      // display only; symbol and digits from the data

// the basket total: checked sum, one currency
KesarPrice.TrySum(a, b, out var total);

// pay: refuse if short, then charge, then grant (ECON-004 order). The id is the basket's own, stable across retries.
var r = m.Purchase("buy:" + basketId, buyer, seller, regionId, total, "kirana checkout", grant: () => GiveItems());
if (!r.Ok) ShowRefusal(r.Code);      // Insufficient, InactiveCurrency, WrongRegionCurrency, NotAuthority, ...
// r.Repeated: this basket was already paid; the grant did NOT run again, and nothing was charged again.

// refund (put-back after paying): in the original currency, never re-exchanged, never more than was paid in total
m.Refund("refund:" + basketId + ":" + lineId, "buy:" + basketId, 1200, "put back");
```

Rules for callers:

- **Ids are permanent and unique per payment.** Use the thing being paid for: `buy:<basket id>`, `pay:<job id>`,
  `fine:<incident id>`. The same id twice is applied once (the second call returns `Repeated` and the stored
  transaction). The same id with different content is refused (`IdConflict`).
- **Grant only on `r.Ok && !r.Repeated`**, or pass `grant:` and the service does it at the right moment. Never grant
  before the call, and never undo a grant after a refusal (the KesarJobs chai pattern is not repeated here).
- **Never compute money with float or double.** Prices, totals and quantities x unit price are `long`; use
  `KesarMoneyMath.TryMul(unitMinor, count, out total)`.
- **Shops sell only in the local currency** of the region where the sale happens (ECON-006). A price in another
  currency is refused with `WrongRegionCurrency`; the player must exchange first (`Quote`, `Exchange`).
- **Co-op:** a client never calls these. It sends an intent with its own request id; the host calls the same method
  with `KesarMoney.ClientTxId(clientId, requestId)` as the id, so a resent intent is applied once.
- Results are synchronous; `m.Applied` (instance event) fires after every applied transaction, on the authority.

## Codes

`Ok, Repeated, NotAuthority, BadId, BadAmount, UnknownCurrency, InactiveCurrency, WrongRegionCurrency, UnknownAccount,
SameAccount, Insufficient, OverBalanceLimit, OverTransactionLimit, IdConflict, RateChanged, ZeroOutput, SameCurrency,
NotRefundable, RefundTooLarge, Overflow`.

## Not in this interface (yet)

The save (M5; see `PROGRESS.md` "Save-schema proposal"), the HUD balance, the exchange counter screen, wages and fines
wiring, NPC money (ECON-001..003, later).
