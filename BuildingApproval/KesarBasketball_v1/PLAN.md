# Kesar basketball court v1: plan status and decisions, 2026-12-24

Written by art agent 7 (SITE_AND_PLAN.md, GAMEPLAY_SPEC.md, PLANS/, SCRIPTS/make_plan.py), finished as a plan by the keeper session
after the agent stopped. The measured plan and its checks are done (PLANS/checks.txt: all PASS, plain Python, no Blender). Nothing is
modelled and nothing is placed: the slot is not occupied, the M4 registry and the city are untouched.

State: planned and checked on paper. Not modelled, not in Unity, not approved. Basketball is milestone M8 (not first-playable).

## What the plan covers
- Slot SLT-001624 (18 x 12 m, the entrance on its east edge): a single-hoop court, board face 3.25 m into the court, free-throw line
  4.6 m, a scaled arc, 1.9 m side run-off, fence, gate (1.2 m), benches, spectator space.
- Ball 0.24 m against a 0.45 m rim (0.105 m clean window), scoring anchor below the rim, rim, board and net told apart for physics,
  ball return, start and 14 challenge spots, all checked on the court with a 0.3 m body.

## Decisions for Ishaan
1. **The slot:** use SLT-001624 for the court (a design swap into a reserved slot, WORLD-002/004), provisionally.
2. **Height limit** for the slot (today 0.0): 4.5 m (fence and hoop top 4.1 m) or 5.0 m with the two light posts.
3. **Scope:** basketball rules are recorded now and built at M8 (PROTOTYPE-004/005); nothing in Unity before then.
4. **Shooting key:** G and F are grab and throw in Kesar (E1). An assisted shot on F while holding the ball, or its own key.
5. **Court lights:** follow WORLD-011 (no shadow-casting light; emissive heads, the shared light budget).
6. **Builder:** Kesar's builder refuses a design on an empty plot today; the Unity session changes that at M8.
7. **Blender:** day and night previews in one supervised window, after the streetlight and retail windows.

## His decisions, 2026-12-24
SLT-001624 provisionally; height limit 5 m including the light posts; single hoop; G picks up the ball, context F shoots with
hold-and-release power (tap to latch, tap to release, for his touchpad), optional aim assist, normal throws elsewhere; lights by
WORLD-011. Extensible for practice, timed challenges, high scores, NPC opponents and rewards through the economy service. Recorded as
LIFE-009 (proposed, M8). Nothing built before M8.
