# Economy

Status: design (2026-12-06). What exists today is marked **(built)**.

## Today (built)

- `Wallet`: one integer coin balance in PlayerPrefs; the only thing allowed to move coins; `TrySpend` refuses
  negatives; buy = refuse, charge, then grant. Store, loadout and upgrades price in coins.
- World mode: coins are *carried* (`GameDirector.CoinsEarned`) and banked by `WorldSession.BankCarried` at autosave
  (every 90 s), leaving, the pause menu's return, and death (25% of the carried amount lost).
- `SaveMigration.Version` raised = `PlayerPrefs.DeleteAll`. **Never raise it** for the new economy.

## Target

- Digital money: chips, terminals, transfers, automatic vehicle payments. No physical cash, so nothing is "carried":
  autosave keeps balances without changing what they mean.
- One currency per country (Sura, Veyra, Namar; names provisional), exchange with fees, accounts per currency.
- Integer money in each currency's smallest unit (`long`). No floats anywhere in money.
- **Ledger:** accounts plus an append-only log of transactions, each with a unique id (and the client's request id in
  co-op). Applying a transaction twice does nothing. Balances are derived from (or checked against) the log. Only the
  ledger moves money; only the host applies transactions (`MULTIPLAYER.md`).
- Income and costs: salaries, business income, rent, loans and repayments, bills, medical charges, transport, vehicle
  costs (registration, fuel, repairs, parking, insurance, impound), visas and tickets.
- Safety nets: free basic public treatment, cheap transport home, no dead end without money.

## Death (his choice 2026-12-06: B with conditional C)

- The player wakes at the **nearest appropriate hospital or clinic**. Charges depend on injury and treatment; basic
  public treatment is free so nobody is stuck.
- A vehicle is impounded with a recovery charge **only when justified** (abandoned on a road, involved in a crime).
- Later: insurance, medical history, co-op revival.
- Until the ledger exists the current 25% carried-coin rule stays (nothing changes before it is replaced).

## Migrating the existing wallet (M2)

1. Read `Wallet.Balance` and `Wallet` lifetime earned from PlayerPrefs; never write or delete them.
2. Create the Sura account with one opening transaction `migrate:wallet:v1` for that balance (conversion rate one coin
   = one Sura unit unless he chooses another). The id makes a second run a no-op.
3. Keep PlayerPrefs untouched until the new save has loaded and verified; rollback = delete the new save folder.
4. Tested on isolated data first: interrupted save, migration twice, rollback, then once on a copy of his real save.

## Decisions for Ishaan

- Currency names and the starting conversion rate of old coins.
