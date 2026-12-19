# Progress

What the orchestra is working on, newest first. One line per finished piece of work: what changed
and where it landed (branch, commit, PR). Workers append; nobody rewrites history here.

<!-- Format: YYYY-MM-DD — <what> — <branch/commit> -->

- 2026-12-17 — Orchestra set up: `.claude/agents`, `.claude/skills`, `docs/` log files — branch `claude/orchestra-setup-103bfc`
- 2026-12-18 — Orchestra smoke run: wiring never loaded, instructions sound; six rewrites from `reflect` — branch `claude/orchestra-reflect-pass`
- 2026-12-19 — Config discovery settled: orchestra loads after the main checkout pull; nesting cleared — branch `claude/orchestra-discovery-note`

- 2026-12-19 Particle budgets moved from twelve literals in SimpleVfx.cs onto FxLayer, scaled by effects quality; smoke/embers/sparks/flames raised at the top tier. EditMode 187/187, PlayMode 17/17. PR #11.

- 2026-12-19 Ground dust scales with the blast and scorch marks fade; SmokeVolumes capped at 32 with least-useful eviction and the per-frame module copy removed; an in-game developer console on a rebindable key, with the keyboard gated so typing cannot drive the game. Two blocking defects found by review and fixed. EditMode 203/203, PlayMode 17/17. PR #11.

- Reverted a wrong "fix": the fixed-wing current law is linear by design, not cubic. Replaced its test with an efficiency check. Logged the Hornet endurance mismatch, the broken -benchmarkFx A/B column, the unverifiable flicker constant and the per-light wind evaluation
- Review caught the efficiency test guarding nothing: extracted DroneController.PusherCurrent so the test calls production code, added a linearity test, corrected three overstated claims in the docs
- Effects inventory landed: the soot and six-way machinery is already there and simply unfed; two builders dispatched (flame soot/fade/heat curve, duplicate vent flames)
- Reviewer found a blocking regression: ended fires reserved their openings and cap slots for the 20 s FxEffect linger, starving new fires; sent back for fix
