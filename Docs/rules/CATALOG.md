# Game rule catalogue: the foundation

Every game rule (what the game does) lives here, one record per rule, in `catalog/<domain>.json`. The readable overview
is the generated [`RULES_INDEX.md`](RULES_INDEX.md) (all rules, every tunable number in one table, all open
questions). Engineering rules (how it is built) stay in `CLAUDE.md`. Set up 2026-12-12 from Ishaan's rulebook v1.0,
his three note pages of the same day and his approved 2026-12-10 crime decision.

## Who decides

- **Ishaan approves; the rules keeper writes.** Only the keeper session (`.claude/rules-keeper.json`, enforced by
  `Tools/hooks/guard-rules-keeper.py`) changes this catalogue, its tools or the index. Other sessions read the rules,
  run `rules.py show/impact` and the checker, and put change requests in `REQUESTS.md`. He hands the role over with
  `! python3 Tools/hooks/guard-rules-keeper.py --add-keeper <session-id> "<name>"` (typed by him, with `!`).
- The keeper adds `proposed` rules and questions. Changing an approved rule's meaning,
  disabling or retiring it needs his words in that conversation; record it as a revision and one `DECISIONS.md` line.
- A conflict between a rule and anything else (code, another doc, another rule) is raised with him, never settled
  silently. Until he answers, the approved rule stands.

## A record

| Field | Meaning |
|---|---|
| `id` | `PREFIX-NNN`, prefix = file name (`law.json` holds `LAW-`). Permanent: never renumbered, never reused |
| `title`, `when`, `rule`, `example` | name, trigger, expected behaviour, one concrete case |
| `revision`, `changes` | revision number, and one dated line per revision; the last line starts `rN ` |
| `approval` | `proposed` (idea) -> `approved` (his) -> `disabled` (kept, switched off) or `retired` (gone, ID reserved) |
| `implementation`, `testing`, `evidence` | `none/partial/done`, `none/written/passing`; anything but `none` needs evidence (file, test) |
| `owner` | the one system that implements it (ARCH-001); other systems only react to its events (ARCH-011) |
| `milestone` | `foundation`, `first-playable`, a `ROADMAP.md` id (`M3`, `G3`), or `later` |
| `depends_on` | rule IDs this one needs. The checker refuses missing IDs, cycles and dependence on a retired rule |
| `parameters` | every number the rule uses (`"TBD"` until decided). Code reads them from data, never types them (ARCH-013) |
| `source`, `questions` | where it came from; what is still undecided (listed in the index for him) |

## Everyday operations

Use `python3 Tools/rules.py` (stdlib only). It bumps the revision, writes the dated `changes` line, regenerates the
index, and undoes the whole edit if the checker refuses it, so a half-made change cannot be left behind:
`show ID`, `impact ID` (every rule that depends on it, directly or not: read this **before** changing a rule),
`approve|disable|retire ID... -m WHY`, `set ID field=value parameters.NAME=value questions-=N -m WHY`,
`add PREFIX title=... owner=... milestone=... when=... rule=... example=... -m WHY` (next free ID, proposed).
Hand edits of the JSON are allowed but must follow the same steps:


- **Add:** append to the domain's file with the next unused number, `revision` 1, `changes` `["r1 <date> <why>"]`.
  New domain: a new `<prefix>.json` (and a new owner system in the checker's `OWNERS`, if needed).
- **Edit:** change the text or parameter, `revision` + 1, add an `rN <date> <what>` line.
- **Disable / retire:** set `approval`, bump the revision, add the line. The record stays; its ID is never reused.
  The checker then names every rule that depended on it: those are the ones to revise.
- **Implement:** cite the ID in the owning code (a comment `// LAW-006`) and in its test; put both paths in `evidence`.
- Then run `python3 Tools/check-game-rules.py --write` (validates, regenerates the index). Without `--write` it only
  checks, and fails when the index is stale. It must pass before a commit that touches the catalogue.

## How rules become code (when their milestone comes)

One owner system per domain (schedule, crime, police, reputation, inventory, ...). Owners publish facts as events
("person died", incident ID) and others react in their own code, so a new rule never edits an unrelated system.
Parameters become validated data assets generated from this catalogue, with a check that the build matches it.
Time-based state (expiry, sleep debt, sentences) is stored as game-time stamps and computed when read (ARCH-012).
Hidden facts (selected witness, unwitnessed kills) stay on the host (ARCH-014). The world itself follows the design /
placement / slot contract in `WORLD_ARCHITECTURE.md` "Designs, placements and slots" (WORLD-001..007).

## Not yet done

- Existing code has not been audited against these rules: level-mode wanted stars and police (2026-11-11), Kirana
  theft records (2026-12-09), death and clinic (`ECONOMY.md`). Their `implementation` stays `none` until audited.
- Renumbering, 2026-12-12: the morning's draft catalogue (PEOPLE-, LAW-, ENCOUNTER-, 15 records, commit 414cb204)
  used its own numbers. Nothing cited them, so it was rebuilt on the rulebook's IDs; its content is kept in the
  matching NPC-, FAMILY-, LIFE-, LAW- and VILLAIN- records.
