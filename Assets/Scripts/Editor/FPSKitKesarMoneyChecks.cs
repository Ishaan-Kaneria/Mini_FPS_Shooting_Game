#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Numerics;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Lane E2: the headless checks of the regional economy's core (ECON-005..008, TIME-004), in pure C# so they also run
    /// outside Unity. FPSKitKesarMoney.Verify runs them in the editor and adds the engine-side checks (data file, rule
    /// parameter, JsonUtility round trip, isolation). Numbers here are test fixtures, not game values.
    /// Each check is written to fail with its rule deleted: e.g. remove the floor in TryConvertDown or the id index and the
    /// round-trip and duplicate checks fail.
    /// </summary>
    public static class FPSKitKesarMoneyChecks
    {
        sealed class Run
        {
            public int fails, passes; public Action<string> say;
            public void Ok(bool c, string what) { if (c) { passes++; say("PASS " + what); } else { fails++; say("FAIL " + what); } }
        }

        /// <summary>A fixture table: three active currencies (A 2 digits, B 2 digits, C 0 digits) plus one inactive (D).
        /// Spread as given; volatility 0 unless stated.</summary>
        public static KesarCurrencyTable Fixture(int spreadBp, int volatilityBp = 0, int reversionBp = 0, bool allActive = true)
        {
            KesarCurrencyDef Def(string id, int digits, long rate) => new KesarCurrencyDef
            {
                id = id, name = "test " + id, symbol = id, minorDigits = digits, region = "r." + id, baseRate = rate, spreadBp = spreadBp,
                lowBp = 8000, highBp = 12000, volatilityBp = volatilityBp, reversionBp = reversionBp, maxBalance = 1000000000, maxTransaction = 100000000,
            };
            var doc = new KesarCurrencyDoc { rateIntervalGameDays = 1, historyLength = 10, maxStepsPerAdvance = 1000000 };
            doc.currencies.Add(Def("A", 2, 10000)); doc.currencies.Add(Def("B", 2, 2500)); doc.currencies.Add(Def("C", 0, 120000)); doc.currencies.Add(Def("D", 2, 10000));
            foreach (var c in doc.currencies) doc.regions.Add(new KesarRegionDef { id = c.region, currency = c.id });
            var problems = new List<string>();
            var t = KesarCurrencyTable.TryBuild(doc, allActive ? new[] { "A", "B", "C" } : new[] { "A" }, problems);
            if (t == null) throw new Exception("fixture table refused: " + string.Join("; ", problems));
            return t;
        }

        /// <summary>Runs every core check; returns the number of failures. `real` is the game's table (data + rule), or null.</summary>
        public static int RunAll(KesarCurrencyTable real, Action<string> say, out int passes)
        {
            var r = new Run { say = say };
            Rounding(r); Conservation(r); NegativesAndOverdrafts(r); Duplicates(r); RatesOffline(r); Regions(r, real); Authority(r);
            passes = r.passes; return r.fails;
        }

        static KesarMoney Service(KesarCurrencyTable t, long seed = 7, Func<bool> auth = null, Func<double> day = null)
        {
            var s = new KesarMoneyState { worldSeed = seed };
            return new KesarMoney(t, s, auth ?? (() => true), day ?? (() => 0));
        }

        static void Fund(KesarMoney m, string holder, string currency, long amount)
        {
            var c = m.Currencies.Get(currency);
            m.Transfer("fund:" + holder + ":" + currency + ":" + m.State.nextSeq, KesarMoney.EconomyOf(c.region), holder, currency, amount, "test funding");
        }

        // ---- 1. rounding both ways ----
        static void Rounding(Run r)
        {
            r.say("-- rounding (ECON-007: toward the house both ways)");
            // the audit's worked example, spread 50 bp each side
            KesarMoneyMath.TryConvertDown(10000, 10000, 50, 2500, 50, out var b);
            r.Ok(b == 39601, $"100.00 A -> B with 50 bp spreads gives 396.01 B (got {b})");
            KesarMoneyMath.TryConvertDown(b, 2500, 50, 10000, 50, out var a);
            r.Ok(a == 9801, $"396.01 B -> A gives 98.01 A, a loss of 1.99 A (got {a})");
            // precision 0
            KesarMoneyMath.TryConvertDown(5, 10000, 0, 120000, 0, out var c0);
            r.Ok(c0 == 0, "0.05 A -> C (0 digits) rounds to zero");
            KesarMoneyMath.TryConvertDown(10001, 10000, 0, 120000, 0, out var c1); KesarMoneyMath.TryConvertDown(c1, 120000, 0, 10000, 0, out var a1);
            r.Ok(c1 == 833 && a1 == 9996, $"no spread: 100.01 A -> 833 C -> 99.96 A (got {c1} C, {a1} A): rounding alone loses");
            // rounding down is never above the exact value, and the target rounding up is the least amount that reaches it
            var rng = new Random(11); bool downOk = true, upOk = true, leastOk = true;
            for (int i = 0; i < 20000; i++)
            {
                long amt = rng.Next(1, 50000000), ra = rng.Next(100, 200000), rb = rng.Next(100, 200000); int sa = rng.Next(0, 200), sb = rng.Next(0, 200);
                KesarMoneyMath.TryConvertDown(amt, ra, sa, rb, sb, out var o);
                var exactNum = (BigInteger)amt * ra * (10000 - sa); var exactDen = (BigInteger)rb * (10000 + sb);
                if ((BigInteger)o * exactDen > exactNum || ((BigInteger)o + 1) * exactDen <= exactNum) downOk = false;
                long target = rng.Next(1, 5000000);
                KesarMoneyMath.TryConvertUpForTarget(target, ra, sa, rb, sb, out var need);
                KesarMoneyMath.TryConvertDown(need, ra, sa, rb, sb, out var got);
                if (got < target) upOk = false;
                if (need > 0) { KesarMoneyMath.TryConvertDown(need - 1, ra, sa, rb, sb, out var less); if (less >= target) leastOk = false; }
            }
            r.Ok(downOk, "20,000 random conversions: the received amount is the exact value rounded down (never up)");
            r.Ok(upOk, "20,000 random fixed targets: the amount paid (rounded up) always reaches the target");
            r.Ok(leastOk, "20,000 random fixed targets: one minor unit less would not reach it (the player pays no more than needed)");
            // the service rounds the same way and refuses a zero output, taking nothing
            var m = Service(Fixture(0)); var p = KesarWalletV2.HolderFor("p"); m.OpenHolder(p, "p", KesarAccountKind.Personal); Fund(m, p, "A", 5);
            var q = m.Quote(p, "r.A", "A", "C", 5);
            r.Ok(q.code == KesarMoneyCode.ZeroOutput && m.Balance(p, "A") == 5, $"exchange whose output rounds to zero is refused and nothing is taken ({q.code}, A {m.Balance(p, "A")})");
            r.Ok(KesarMoneyMath.Format(12345, 2, "K", false) == "K 123.45" && KesarMoneyMath.Format(5, 2, "K", false) == "K 0.05" && KesarMoneyMath.Format(833, 0, "C", true) == "833 C" && KesarMoneyMath.Format(-7, 3, "", false) == "-0.007",
                "display: integer formatting by the currency's digits (no float)");
            r.Ok(KesarMoneyMath.TryConvertDown(long.MaxValue, 200000, 0, 1, 0, out _) == false, "a conversion that would not fit a long is refused, never wrapped");
        }

        // ---- 2. conservation ----
        static void Conservation(Run r)
        {
            r.say("-- conservation (no money created by exchange round trips; every currency sums to zero)");
            foreach (var spread in new[] { 0, 25, 50 })
            {
                var t = Fixture(spread); var rng = new Random(100 + spread); bool loopOk = true, valueOk = true; int trips = 0;
                string[] ids = { "A", "B", "C" };
                for (int i = 0; i < 30000; i++)
                {
                    var x = ids[rng.Next(3)]; var y = ids[rng.Next(3)]; if (x == y) continue;
                    var z = ids[rng.Next(3)];
                    long rx = t.Get(x).baseRate * rng.Next(8000, 12001) / 10000, ry = t.Get(y).baseRate * rng.Next(8000, 12001) / 10000, rz = t.Get(z).baseRate * rng.Next(8000, 12001) / 10000;
                    long start = rng.Next(1, 100000000);
                    KesarMoneyMath.TryConvertDown(start, rx, spread, ry, spread, out var mid);
                    long back;
                    if (z == x || z == y) KesarMoneyMath.TryConvertDown(mid, ry, spread, rx, spread, out back);
                    else { KesarMoneyMath.TryConvertDown(mid, ry, spread, rz, spread, out var m2); KesarMoneyMath.TryConvertDown(m2, rz, spread, rx, spread, out back); }
                    trips++;
                    if (back > start) loopOk = false;
                    if ((BigInteger)mid * ry > (BigInteger)start * rx) valueOk = false;
                }
                r.Ok(loopOk, $"spread {spread} bp: {trips:N0} random round trips and three-currency loops at random in-bounds rates: none ends above its start");
                r.Ok(valueOk, $"spread {spread} bp: no single exchange gives more reference value than it takes");
            }
            // through the service: many random operations, then the ledger audit
            var ms = Service(Fixture(50)); var rnd = new Random(5); string[] cur = { "A", "B", "C" };
            var players = new[] { "char:p1", "char:p2", "char:p3" };
            foreach (var p in players) { ms.OpenHolder(p, p, KesarAccountKind.Personal); foreach (var c in cur) Fund(ms, p, c, 1000000); }
            ms.OpenHolder("shop:s1", "s1", KesarAccountKind.Business);
            BigInteger before = 0; foreach (var p in players) foreach (var c in cur) before += (BigInteger)ms.Balance(p, c) * ms.Rates.Rate(c);
            int applied = 0;
            for (int i = 0; i < 5000; i++)
            {
                var p = players[rnd.Next(3)]; var x = cur[rnd.Next(3)]; var y = cur[rnd.Next(3)];
                KesarMoneyResult res;
                switch (rnd.Next(3))
                {
                    case 0: res = x == y ? new KesarMoneyResult(KesarMoneyCode.SameCurrency, null, "") : ms.Exchange("x" + i, ms.Quote(p, "r." + x, x, y, rnd.Next(1, 300000)), "t"); break;
                    case 1: res = ms.Transfer("t" + i, p, players[rnd.Next(3)], x, rnd.Next(1, 200000), "t"); break;
                    default: res = ms.Purchase("b" + i, p, "shop:s1", "r." + x, new KesarPrice(x, rnd.Next(1, 50000)), "t"); break;
                }
                if (res.Code == KesarMoneyCode.Ok) applied++;
            }
            var audit = ms.Audit();
            r.Ok(audit.Count == 0, $"5,000 random exchanges, transfers and purchases ({applied:N0} applied): balances equal the log, every currency sums to zero over all holders, none negative ({(audit.Count == 0 ? "clean" : audit[0])})");
            BigInteger after = 0; foreach (var p in players) foreach (var c in cur) after += (BigInteger)ms.Balance(p, c) * ms.Rates.Rate(c);
            BigInteger shop = 0; foreach (var c in cur) shop += (BigInteger)ms.Balance("shop:s1", c) * ms.Rates.Rate(c);
            r.Ok(after + shop <= before, "the players and the shop together hold no more reference value than the players started with (exchanges only lose)");
            // exchange is atomic: a short exchange moves nothing in either currency
            var m = Service(Fixture(50)); m.OpenHolder("char:q", "q", KesarAccountKind.Personal); Fund(m, "char:q", "A", 1000);
            var q = m.Quote("char:q", "r.A", "A", "B", 5000); var ex = m.Exchange("ex1", q, "t");
            r.Ok(ex.Code == KesarMoneyCode.Insufficient && m.Balance("char:q", "A") == 1000 && m.Balance("char:q", "B") == 0 && m.Balance(KesarMoney.DeskOf("r.A"), "B") == 0,
                $"an exchange larger than the balance is refused whole: neither currency moves ({ex.Code})");
            var ok = m.Exchange("ex2", m.Quote("char:q", "r.A", "A", "B", 1000), "t");
            r.Ok(ok.Code == KesarMoneyCode.Ok && ok.Tx.legs.Count == 4 && m.Balance("char:q", "A") == 0 && m.Balance("char:q", "B") > 0 && m.Audit().Count == 0, "an exchange is one transaction of four legs, applied whole");
        }

        // ---- 3. negatives and overdrafts ----
        static void NegativesAndOverdrafts(Run r)
        {
            r.say("-- refusal of negatives and overdrafts (ECON-004 order: refuse if short, then charge, then grant)");
            var m = Service(Fixture(0)); var p = "char:p"; m.OpenHolder(p, "p", KesarAccountKind.Personal); m.OpenHolder("shop:s", "s", KesarAccountKind.Business);
            r.Ok(m.Balance(p, "A") == 0 && m.Balance(p, "B") == 0 && m.Balance(p, "C") == 0 && m.Audit().Count == 0, "ECON-008: a new holder has zero in every currency, and opening it creates no money");
            Fund(m, p, "A", 1000);
            bool granted = false;
            var neg = m.Purchase("buy:neg", p, "shop:s", "r.A", new KesarPrice("A", -10), "t", () => granted = true);
            var zero = m.Purchase("buy:zero", p, "shop:s", "r.A", new KesarPrice("A", 0), "t", () => granted = true);
            r.Ok(neg.Code == KesarMoneyCode.BadAmount && zero.Code == KesarMoneyCode.BadAmount && !granted && m.Balance(p, "A") == 1000, "negative and zero amounts are refused, nothing granted");
            var tneg = m.Transfer("t:neg", p, "shop:s", "A", -5, "t"); var pneg = m.Pay("p:neg", KesarMoney.EconomyOf("r.A"), p, "r.A", -5, "t");
            r.Ok(tneg.Code == KesarMoneyCode.BadAmount && pneg.Code == KesarMoneyCode.BadAmount, "negative transfer and payment refused (no reversed direction through a sign)");
            var over = m.Purchase("buy:big", p, "shop:s", "r.A", new KesarPrice("A", 1001), "t", () => granted = true);
            r.Ok(over.Code == KesarMoneyCode.Insufficient && !granted && m.Balance(p, "A") == 1000 && m.Balance("shop:s", "A") == 0, "a purchase 0.01 above the balance is refused first: nothing charged, nothing granted");
            var exact = m.Purchase("buy:exact", p, "shop:s", "r.A", new KesarPrice("A", 1000), "t", () => granted = true);
            r.Ok(exact.Code == KesarMoneyCode.Ok && granted && m.Balance(p, "A") == 0, "the exact balance buys: charged, then granted, balance zero (never below)");
            var od = m.Transfer("t:od", p, "shop:s", "A", 1, "t");
            r.Ok(od.Code == KesarMoneyCode.Insufficient && m.Balance(p, "A") == 0, "a transfer from an empty balance is refused");
            var shopOd = m.Transfer("t:shop", "shop:s", p, "A", 1001, "t");
            r.Ok(shopOd.Code == KesarMoneyCode.Insufficient, "a business cannot go below zero either");
            var huge = m.Pay("p:huge", KesarMoney.EconomyOf("r.A"), p, "r.A", long.MaxValue, "t");
            r.Ok(huge.Code == KesarMoneyCode.OverTransactionLimit && m.Balance(p, "A") == 0, "an amount above the transaction limit (long.MaxValue) is refused, no overflow");
            var cap = Fixture(0).Get("A").maxBalance; bool capped = true;
            for (int i = 0; m.Balance(p, "A") + 100000000 <= cap; i++) if (!m.Pay("p:fill" + i, KesarMoney.EconomyOf("r.A"), p, "r.A", 100000000, "t").Ok) { capped = false; break; }
            var above = m.Pay("p:above", KesarMoney.EconomyOf("r.A"), p, "r.A", 100000000, "t");
            r.Ok(capped && above.Code == KesarMoneyCode.OverBalanceLimit && m.Balance(p, "A") <= cap, $"filling to the balance limit works and one more is refused ({above.Code})");
            var self = m.Transfer("t:self", p, p, "A", 1, "t");
            r.Ok(self.Code == KesarMoneyCode.SameAccount, "a transfer to oneself is refused");
            var unknown = m.Transfer("t:unk", p, "char:nobody", "A", 1, "t");
            r.Ok(unknown.Code == KesarMoneyCode.UnknownAccount, "an unknown holder is refused");
            // refunds: original currency, never more than paid in total
            var m2 = Service(Fixture(0)); m2.OpenHolder(p, "p", KesarAccountKind.Personal); m2.OpenHolder("shop:s", "s", KesarAccountKind.Business); Fund(m2, p, "A", 500);
            m2.Purchase("buy:1", p, "shop:s", "r.A", new KesarPrice("A", 300), "t");
            var rf1 = m2.Refund("rf:1", "buy:1", 200, "put back"); var rf2 = m2.Refund("rf:2", "buy:1", 101, "put back"); var rf3 = m2.Refund("rf:3", "buy:1", 100, "put back");
            r.Ok(rf1.Code == KesarMoneyCode.Ok && rf2.Code == KesarMoneyCode.RefundTooLarge && rf3.Code == KesarMoneyCode.Ok && m2.Balance(p, "A") == 500 && m2.Balance("shop:s", "A") == 0,
                "refunds return the original currency and never total more than the purchase (200 + 100 of 300; 101 more refused)");
            r.Ok(m2.Refund("rf:x", "fund:none", 1, "t").Code == KesarMoneyCode.NotRefundable, "a refund of an unknown transaction is refused");
        }

        // ---- 4. duplicate payments ----
        static void Duplicates(Run r)
        {
            r.say("-- duplicate-payment refusal (idempotent transaction ids)");
            var m = Service(Fixture(0)); var p = "char:p"; m.OpenHolder(p, "p", KesarAccountKind.Personal); m.OpenHolder("shop:s", "s", KesarAccountKind.Business);
            var eco = KesarMoney.EconomyOf("r.A");
            var a = m.Pay("pay:job.desai-groceries", eco, p, "r.A", 1500, "delivery");
            var b = m.Pay("pay:job.desai-groceries", eco, p, "r.A", 1500, "delivery");
            r.Ok(a.Code == KesarMoneyCode.Ok && b.Code == KesarMoneyCode.Repeated && b.Tx == a.Tx && m.Balance(p, "A") == 1500, "the same job paid twice is paid once; the second call gets the stored transaction back");
            var c = m.Pay("pay:job.desai-groceries", eco, p, "r.A", 9999, "delivery");
            r.Ok(c.Code == KesarMoneyCode.IdConflict && m.Balance(p, "A") == 1500, "the same id with a different amount is refused (IdConflict), not paid");
            int grants = 0;
            var p1 = m.Purchase("buy:basket-7", p, "shop:s", "r.A", new KesarPrice("A", 400), "t", () => grants++);
            var p2 = m.Purchase("buy:basket-7", p, "shop:s", "r.A", new KesarPrice("A", 400), "t", () => grants++);
            r.Ok(p1.Code == KesarMoneyCode.Ok && p2.Repeated && grants == 1 && m.Balance(p, "A") == 1100, "a basket paid twice is charged once and granted once");
            var id = KesarMoney.ClientTxId(3, "req-41");
            var c1 = m.Transfer(id, p, "shop:s", "A", 100, "co-op intent"); var c2 = m.Transfer(id, p, "shop:s", "A", 100, "co-op intent (resent)");
            r.Ok(c1.Code == KesarMoneyCode.Ok && c2.Repeated && m.Balance(p, "A") == 1000 && id == "c3:req-41", "a resent co-op intent (client id + request id) is applied once");
            var refusedFirst = m.Purchase("buy:later", p, "shop:s", "r.A", new KesarPrice("A", 5000), "t");
            Fund(m, p, "A", 5000);
            var retried = m.Purchase("buy:later", p, "shop:s", "r.A", new KesarPrice("A", 5000), "t");
            r.Ok(refusedFirst.Code == KesarMoneyCode.Insufficient && retried.Code == KesarMoneyCode.Ok, "a refused attempt does not use up its id: the same purchase succeeds after earning");
            var dupRefund1 = m.Refund("rf:b7", "buy:basket-7", 400, "t"); var dupRefund2 = m.Refund("rf:b7", "buy:basket-7", 400, "t");
            r.Ok(dupRefund1.Code == KesarMoneyCode.Ok && dupRefund2.Repeated && m.Ledger.RefundedOf("buy:basket-7") == 400, "a refund sent twice is refunded once");
            var imp = m.ImportPaidId("pay:job.mehta-sweets", "M5 migration: paid in demo credits"); var again = m.Pay("pay:job.mehta-sweets", eco, p, "r.A", 1500, "delivery");
            r.Ok(imp.Code == KesarMoneyCode.Ok && again.Code == KesarMoneyCode.IdConflict && m.Audit().Count == 0, "an id imported from the demo ledger (M5 plan) is never paid again in the new currency");
            // the index is rebuilt from the saved list: a reloaded ledger still refuses old ids
            var reloaded = new KesarMoney(m.Currencies, m.State, () => true, () => 0);
            r.Ok(reloaded.Pay("pay:job.desai-groceries", eco, p, "r.A", 1500, "delivery").Repeated, "after a reload (index rebuilt from the log) the old id is still refused");
        }

        // ---- 5. offline simulation bounds ----
        static void RatesOffline(Run r)
        {
            r.say("-- offline rate simulation (ECON-007, TIME-001/004)");
            var t = Fixture(50, volatilityBp: 30, reversionBp: 50);
            var m = Service(t, seed: 230012);
            int steps = m.Rates.AdvanceTo(100000);
            bool inBounds = true, stepOk = true; long maxSeen = 0;
            var prev = new Dictionary<long, long>();
            foreach (var c in t.All)
            {
                long lo = KesarCurrencyTable.LowRate(c), hi = KesarCurrencyTable.HighRate(c), last = c.baseRate;
                // replay the whole walk (history keeps only the last fixes)
                for (long k = 1; k <= 100000; k++)
                {
                    long next = KesarRateBook.Step(c, last, 230012, k);
                    if (next < lo || next > hi) inBounds = false;
                    long rel = (long)(BigInteger.Abs((BigInteger)next - last) * 10000 / last);
                    if (rel > maxSeen) maxSeen = rel;
                    if (BigInteger.Abs((BigInteger)next - last) * 10000 > (BigInteger)KesarCurrencyTable.MaxStepBp(c) * last) stepOk = false;
                    last = next;
                }
                if (last != m.Rates.Rate(c.id)) inBounds = false;
            }
            r.Ok(steps == 100000 && inBounds, "100,000 intervals for four currencies: every rate stays inside its bounds, and the book matches a replay");
            r.Ok(stepOk, $"no step moves a rate more than its largest step ({maxSeen} bp seen), which the data check keeps within the spread");
            // with no pull back the walk reaches its bounds, and the clamp holds it there
            var free = Fixture(50, volatilityBp: 40, reversionBp: 0); int atLow = 0, atHigh = 0; bool freeIn = true;
            foreach (var c in free.All)
            {
                long lo = KesarCurrencyTable.LowRate(c), hi = KesarCurrencyTable.HighRate(c), last = c.baseRate;
                for (long k = 1; k <= 200000; k++)
                {
                    last = KesarRateBook.Step(c, last, 99, k);
                    if (last < lo || last > hi) freeIn = false;
                    if (last == lo) atLow++; if (last == hi) atHigh++;
                }
            }
            r.Ok(freeIn && atLow > 0 && atHigh > 0, $"a walk with no pull back touches both bounds ({atLow} fixes at the low, {atHigh} at the high) and never passes them");
            // a round trip across one step never gains (largest step <= spread)
            bool oneStepOk = true; var rng = new Random(9);
            foreach (var x in t.All) foreach (var y in t.All)
            {
                if (x == y) continue; long rx = x.baseRate, ry = y.baseRate;
                for (long k = 1; k <= 3000; k++)
                {
                    long nx = KesarRateBook.Step(x, rx, 1, k), ny = KesarRateBook.Step(y, ry, 1, k);
                    long amt = rng.Next(100, 10000000);
                    KesarMoneyMath.TryConvertDown(amt, rx, x.spreadBp, ry, y.spreadBp, out var mid);
                    KesarMoneyMath.TryConvertDown(mid, ny, y.spreadBp, nx, x.spreadBp, out var back);
                    if (back > amt) oneStepOk = false;
                    rx = nx; ry = ny;
                }
            }
            r.Ok(oneStepOk, "exchanging out before a rate step and back after it never gains (every pair, 3,000 steps)");
            // reproducible, path independent, never backwards
            var m1 = Service(t, seed: 42); var m2 = Service(t, seed: 42); var m3 = Service(t, seed: 43);
            m1.Rates.AdvanceTo(500);
            var chunked = new KesarMoney(Fixture(50, 30, 50), new KesarMoneyState { worldSeed = 42 }, () => true, () => 0);
            for (long k = 7; k < 500; k += 7) chunked.Rates.AdvanceTo(k);
            chunked.Rates.AdvanceTo(500); m2.Rates.AdvanceTo(500); m3.Rates.AdvanceTo(500);
            bool same = true, differs = false;
            foreach (var c in t.All) { if (m1.Rates.Rate(c.id) != m2.Rates.Rate(c.id) || m1.Rates.Rate(c.id) != chunked.Rates.Rate(c.id)) same = false; if (m1.Rates.Rate(c.id) != m3.Rates.Rate(c.id)) differs = true; }
            r.Ok(same, "the same world seed gives the same rates, in one advance or in 72 small ones");
            r.Ok(differs, "another world seed gives other rates");
            var snapshot = m1.Rates.Rate("A"); int back1 = m1.Rates.AdvanceTo(100);
            r.Ok(back1 == 0 && m1.Rates.Rate("A") == snapshot && m1.Rates.Interval == 500, "an earlier interval never moves the rates back");
            // the clock decides: a stopped clock (closed or paused, TIME-004/005) moves nothing; never per frame
            double day = 3.2; var mc = Service(t, seed: 5, day: () => day);
            int s1 = mc.AdvanceRates(day); var rA = mc.Rates.Rate("A");
            int s2 = 0; for (int i = 0; i < 1000; i++) s2 += mc.AdvanceRates(day);
            day = 3.99; int s3 = mc.AdvanceRates(day); bool still = mc.Rates.Rate("A") == rA;
            day = 4.0; int s4 = mc.AdvanceRates(day);
            r.Ok(s1 == 3 && s2 == 0 && s3 == 0 && still && s4 == 1, $"rates follow the world clock's intervals only: day 3.2 -> 3 steps, the same time 1,000 more frames -> 0, 3.99 -> 0, 4.0 -> 1 ({s1}/{s2}/{s3}/{s4})");
            var cap = new KesarCurrencyDoc { rateIntervalGameDays = 1, historyLength = 5, maxStepsPerAdvance = 10, currencies = Fixture(50, 30, 50).Doc.currencies, regions = Fixture(50, 30, 50).Doc.regions };
            var tc = KesarCurrencyTable.TryBuild(cap, new[] { "A" }, new List<string>()); var mcap = Service(tc, seed: 42);
            int first = mcap.Rates.AdvanceTo(500), total = first; while (mcap.Rates.Interval < 500) total += mcap.Rates.AdvanceTo(500);
            r.Ok(first == 10 && total == 500 && mcap.Rates.Rate("A") == m1.Rates.Rate("A"), "a long catch-up is spread over calls (10 steps per call here) and ends at the same rates");
            int hist = 0; foreach (var _ in mcap.Rates.History("A")) hist++;
            r.Ok(hist == 5, $"the history keeps the configured number of fixes per currency ({hist})");
            // a quote from before a step is refused
            var mq = Service(Fixture(50, 30, 50)); mq.OpenHolder("char:p", "p", KesarAccountKind.Personal); Fund(mq, "char:p", "A", 100000);
            var q = mq.Quote("char:p", "r.A", "A", "B", 10000); mq.Rates.AdvanceTo(mq.Rates.Interval + 1);
            var stale = mq.Exchange("ex:stale", q, "t");
            r.Ok(stale.Code == KesarMoneyCode.RateChanged && mq.Balance("char:p", "A") == 100000, "a quote from the previous interval is refused (RateChanged) and nothing moves");
            // the data check refuses a currency whose step could beat its spread
            var bad = new KesarCurrencyDoc(); bad.currencies.Add(new KesarCurrencyDef { id = "X", region = "x", baseRate = 100, spreadBp = 10, lowBp = 5000, highBp = 15000, volatilityBp = 30 });
            var probs = new List<string>();
            r.Ok(KesarCurrencyTable.TryBuild(bad, new[] { "X" }, probs) == null && probs.Exists(s => s.Contains("exceeds the spread")), "data with volatility above the spread is refused at load");
            var none = Service(Fixture(50, 30, 50), auth: () => false); int ns = none.AdvanceRates(10);
            r.Ok(ns == 0 && none.Rates.Interval == 0, "only the authority advances the rates (clients receive the host's fixes)");
        }

        // ---- 6. regions and inactive currencies ----
        static void Regions(Run r, KesarCurrencyTable real)
        {
            r.say("-- regional currencies (ECON-005/006)");
            var t = Fixture(50, allActive: false);   // only A active, as Kesar is today
            var m = Service(t); var p = "char:p"; m.OpenHolder(p, "p", KesarAccountKind.Personal); m.OpenHolder("shop:s", "s", KesarAccountKind.Business);
            m.Pay("pay:1", KesarMoney.EconomyOf("r.A"), p, "r.A", 5000, "wage");
            var buyB = m.Purchase("buy:b", p, "shop:s", "r.A", new KesarPrice("B", 10), "t");
            var payB = m.Pay("pay:b", KesarMoney.EconomyOf("r.B"), p, "r.B", 10, "t");
            var trB = m.Transfer("t:b", p, "shop:s", "B", 10, "t");
            var qB = m.Quote(p, "r.A", "A", "B", 1000);
            var unk = m.Purchase("buy:z", p, "shop:s", "r.A", new KesarPrice("Z", 10), "t");
            r.Ok(buyB.Code == KesarMoneyCode.InactiveCurrency && payB.Code == KesarMoneyCode.InactiveCurrency && trB.Code == KesarMoneyCode.InactiveCurrency && qB.code == KesarMoneyCode.InactiveCurrency,
                $"a configured but inactive currency is refused by purchase, payment, transfer and exchange ({buyB.Code}, {payB.Code}, {trB.Code}, {qB.code})");
            r.Ok(unk.Code == KesarMoneyCode.UnknownCurrency && m.Balance(p, "A") == 5000, "an unknown currency is refused; the balance is untouched");
            r.Ok(t.LocalCurrency("r.A") == "A" && t.LocalCurrency("r.B") == null && t.LocalCurrency("nowhere") == null, "the local currency is the region's, and none where the region's currency is inactive");
            // several currencies at once; travel converts nothing; local shops want local money
            var ta = Fixture(50); var mt = Service(ta); mt.OpenHolder(p, "p", KesarAccountKind.Personal); mt.OpenHolder("shop:b", "b", KesarAccountKind.Business);
            mt.Pay("pay:a", KesarMoney.EconomyOf("r.A"), p, "r.A", 5000, "wage"); mt.Pay("pay:b", KesarMoney.EconomyOf("r.B"), p, "r.B", 700, "wage");
            var w = new KesarWalletV2(mt, p);
            var held = w.Balances();
            r.Ok(held.Count == 2 && w.Balance("A") == 5000 && w.Balance("B") == 700, "ECON-006: one holder keeps balances in two currencies at once");
            var wrong = mt.Purchase("buy:wrong", p, "shop:b", "r.B", new KesarPrice("A", 100), "t");
            r.Ok(wrong.Code == KesarMoneyCode.WrongRegionCurrency && w.Balance("A") == 5000, "a shop in region B refuses a price in A (exchange first); nothing converts by itself");
            var local = mt.Purchase("buy:local", p, "shop:b", "r.B", new KesarPrice("B", 100), "t");
            r.Ok(local.Ok && w.Balance("B") == 600 && w.Balance("A") == 5000 && w.Local("r.B").minor == 600, "the same shop sells in B; the A balance is untouched");
            var wageWrongRegion = mt.Pay("pay:x", KesarMoney.EconomyOf("r.A"), p, "r.B", 100, "t");
            r.Ok(wageWrongRegion.Ok && wageWrongRegion.Tx.legs[0].currency == "B", "a payment takes the currency of the region where it happens");
            if (real != null)
            {
                bool onlyKesar = true; int active = 0, provisional = 0;
                foreach (var c in real.All) { if (real.IsActive(c.id)) { active++; if (c.id != "kesar") onlyKesar = false; } if (c.provisional) provisional++; }
                r.Ok(onlyKesar && active == 1 && real.LocalCurrency("kesar") == "kesar", $"game data: only Kesar's currency is active ({active} active of {real.All.Count})");
                r.Ok(provisional == real.All.Count, $"game data: every currency is marked provisional (names, symbols and rates await Ishaan: {provisional}/{real.All.Count})");
                var mr = Service(real); mr.OpenHolder(p, "p", KesarAccountKind.Personal); mr.OpenHolder("shop:s", "s", KesarAccountKind.Business);
                string other = null; foreach (var c in real.All) if (!real.IsActive(c.id)) { other = c.id; break; }
                if (other != null)
                {
                    var inK = mr.Purchase("buy:o", p, "shop:s", "kesar", new KesarPrice(other, 10), "t");
                    var ex = mr.Quote(p, "kesar", "kesar", other, 1000);
                    r.Ok(inK.Code == KesarMoneyCode.InactiveCurrency && ex.code == KesarMoneyCode.InactiveCurrency, $"game data: '{other}' is refused in Kesar for a purchase and an exchange ({inK.Code}, {ex.code})");
                }
                else r.Ok(true, "game data: no inactive currency configured to test");
            }
        }

        // ---- 7. host authority ----
        static void Authority(Run r)
        {
            r.say("-- host authority (NetSession.IsAuthority decides)");
            bool host = true; var m = Service(Fixture(0), auth: () => host); var p = "char:p";
            m.OpenHolder(p, "p", KesarAccountKind.Personal); m.OpenHolder("shop:s", "s", KesarAccountKind.Business); Fund(m, p, "A", 1000);
            int txs = m.State.transactions.Count; host = false;
            var codes = new[]
            {
                m.Purchase("buy:c", p, "shop:s", "r.A", new KesarPrice("A", 10), "t").Code, m.Pay("pay:c", KesarMoney.EconomyOf("r.A"), p, "r.A", 10, "t").Code,
                m.Transfer("t:c", p, "shop:s", "A", 10, "t").Code, m.Refund("rf:c", "x", 1, "t").Code, m.ImportPaidId("imp:c", "t").Code,
                m.OpenHolder("char:new", "n", KesarAccountKind.Personal).Code,
            };
            bool all = Array.TrueForAll(codes, c => c == KesarMoneyCode.NotAuthority);
            r.Ok(all && m.State.transactions.Count == txs && m.Balance(p, "A") == 1000, "a client (not the authority) moves nothing: every operation is refused with NotAuthority");
        }
    }
}
#endif
