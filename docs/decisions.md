# Decisions

Choices that are not obvious from the code, with the reason and the source. A decision stays here
even after the code moves, so nobody re-litigates it.

<!-- Format:
## YYYY-MM-DD — <decision>
**Why:** <reason>
**Source:** <URL, or "balance — deliberately abstract">
**Touches:** <files>
-->

## 2026-12-17 — Orchestrator is Opus at xhigh effort, workers are Haiku

**Why:** Planning, briefing and verification need the strong model; research, mechanical edits,
test runs and checklist reviews do not. Opus writes the briefs and checks every result, Haiku
does the volume. Opus input/output is 40x the price of Haiku's, so the split is where the cost
goes.
**Source:** https://platform.claude.com/pricing — balance of model split is a judgement call.
**Touches:** `.claude/settings.json`, `.claude/agents/*.md`

## 2026-12-18 — Workers cite only lines they printed, and only sources they opened

**Why:** The orchestra's first smoke run put both briefs through stand-in workers with the skill
text pasted in. The research brief came back with 39 of ~40 `file:line` references exact and one
wrong — `DroneController.cs:269-273` cited for `TotalMass`/`ApplyMass`, which are at 220 and 226;
269-273 is `SetHome`/`SetInput`. A cited *range* is where that kind of near miss hides. Separately,
five source URLs reached the report and two of them cannot be fetched at all (optics.org serves an
empty body, getfpv.com returns 403), with one figure resting on nothing — the old "two independent
sources beat one" line is what pressured the extra links in. So `explore/SKILL.md` now gives a
procedure instead of a prohibition: cite the single declaration line from a search that printed it,
quote a sentence from each page in SOURCES, and send an unfetchable page to UNKNOWN.
**Source:** this repo's own run; the figures are internal, not public claims.
**Touches:** `.claude/skills/explore/SKILL.md` §1 §2 §4 §5

## 2026-12-18 — A diff that makes an old defect bite is BLOCKING, not PRE-EXISTING

**Why:** The review brief's only finding that mattered was of this kind, and the previous wording
("pre-existing problems go under PRE-EXISTING") would have let a weaker worker file it away and
pass the diff. The rule now says to split such a finding: the diff's part under BLOCKING, the older
cause under PRE-EXISTING, as one finding. `review-pass/SKILL.md` §C also gained the missing row for
a check that *passes* — clean checks had been landing under RULE BREAKS, which reads as a defect.
**Source:** this repo's own run.
**Touches:** `.claude/agents/reviewer.md`, `.claude/skills/review-pass/SKILL.md` §C

## 2026-12-18 — Every worker report has a NOTES section

**Why:** The report shapes ended at their last data section and the researcher's said "in this
shape, and nothing else", so both workers invented sections of their own to hold method notes and
caveats — exactly what the shape was meant to prevent. A report format with no room for a caveat
does not stop caveats; it stops them being findable.
**Source:** this repo's own run.
**Touches:** all four files in `.claude/agents/`

## 2026-12-19 — The orchestra loads; the smoke run failed on a stale checkout, not on nesting

**Why:** The first smoke run reported that nothing loaded — no agents, no project skills, no
`CLAUDE_CODE_SUBAGENT_MODEL` — and blamed the worktree's position inside the project's own
`.claude/worktrees/`. Two probes settled it. The main checkout had simply never been pulled: it
fast-forwarded `e29bbf9` → `0068d24`, 14 files, no collision with its 45 dirty Unity assets. A
session started in the worktree afterwards registered all four agents, dispatched `researcher` and
got a real finding back (`GameLayers`, line 8), listed all five skills, and had
`CLAUDE_CODE_SUBAGENT_MODEL=haiku` set. Nesting does not defeat discovery.

The ordering is the evidence, and it carries one caveat worth keeping: the worktree saw nothing
while the main checkout had no `.claude/`, and saw everything once it did. That points at project
config in a worktree resolving against the **main checkout**, not the worktree's own copy — which
is why `issues.md` still carries that question. Until it is answered, change `.claude/` in the main
checkout, not in a worktree.

What could not be measured: `claude -p` will not start from inside an app session or from a
subagent of one — the stored OAuth session is expired, and only `claude auth login` in a terminal
fixes it. Every fresh-process probe in this round failed on that.
**Source:** this repo's own sessions; no public claim involved.
**Touches:** `docs/issues.md`, and the whole of `.claude/`


## The fixed wing's battery draw stays linear in throttle; only the quad's motors cube

An audit found the quadcopter drawing current as the cube of its motor command while the fixed-wing
pusher drew it linearly, with a comment five lines above the quad site stating the cubic law. It read
as an obvious oversight, and I briefed it as one: "same propeller physics, make them match". That was
wrong, and the builder did as asked, so the error is mine.

The two use different thrust laws, so they must use different current laws.

- The quad: thrust goes as rpm^2 and shaft power as rpm^3, so current goes as the cube of the command.
  `DroneController.PropCurrent` is correct and unchanged.
- The fixed wing: `FixedWingAero.Thrust` is `throttle * min(staticThrust, thrustPower / airspeed)`, so
  thrust is **linear** in the command. Shaft power is thrust times airspeed, so it is linear too, and
  so is the current.

Checked on the Hornet at its 31 m/s cruise: level drag is 19.2 N against 60 N available, so
`FixedWingAero.CruiseThrottle` is 0.320 and the shaft needs 596 W. The linear law draws 22.4 A from the
12S pack, which is 995 W in for 596 W out: a motor-and-propeller efficiency of 60 %. The cubic law draws
2.3 A, or 102 W in for the same 596 W out: an efficiency of 584 %. A perpetual motion machine.

No test caught it; the audit did. The test written alongside the cube asserted that the code did what the
brief said, and the brief was wrong, so it passed. (That test existed only inside uncommitted work and so
appears in no diff against `main`.) It is replaced by two tests that call the production law through a new
`DroneController.PusherCurrent` helper: `CruiseDrawImpliesAPhysicalEfficiency` pins the magnitude at cruise
(implied efficiency inside (0.25, 1)) and `PusherCurrentIsLinearInTheCommand` pins the shape, so neither a
cube nor a square can pass.

A first attempt at that guard failed review and is worth recording, because it repeated the original mistake
one level up: the test recomputed `maxCurrentPerMotor * throttle` inline instead of calling the production
code, which lived inside the private `StepFixedWing`. Cubing the production line again would have left the
suite green. A test that hand-copies the formula it guards asserts the comment, not the code.

**Source:** the project's own `FixedWingAero` thrust law, plus the arithmetic above — internal consistency,
not a published number. Stated plainly because review raised it: `CLAUDE.md`'s sourcing rule has no exemption
for that, and the gap here is the 60 % motor-and-propeller efficiency, which is a plausible target but is not
cited to anything. The 584 % figure needs no source: it fails against conservation of energy at any pack
voltage below about 259 V.
**Touches:** `Scripts/Drone/DroneController.cs` (the pusher's draw and `PropCurrent`'s doc),
`Tests/EditMode/FixedWingTests.cs`, `Tests/EditMode/FlightMathTests.cs`

**Lesson for briefs:** before telling a worker to unify two formulas because they model "the same
physics", check what feeds them. Here both are propellers, but one's thrust is quadratic in its command
and the other's is linear, and that difference is the whole answer.


## Reflect: two rules from the fixed-wing current mistake

`unity-code` gained "Tests call the code, never a copy of it", with the mutation check as the proof
step: break the helper on purpose, watch the test fail, restore. This session produced two tests that
hand-copied the formula they guarded and stayed green while the production code was wrong — one from a
builder, one from the orchestrator, so it is not a worker-level slip.

`builder.md` gained permission to reject a brief's premise: when told to make two pieces of code agree
because they model the same thing, check what feeds each first, and report a false premise as a
successful run.

`CLAUDE.md`'s orchestrator rules gained the matching half: a brief states the goal and the constraint,
not the mechanism's justification as settled fact.

**Source:** this session. See the fixed-wing entry above for the mistake itself.
**Touches:** `.claude/skills/unity-code/SKILL.md`, `.claude/agents/builder.md`, `CLAUDE.md`

## Flame rationing: a per-vehicle cap of 4, hottest fire first (2026-12-20)

A burning vehicle used to light one flame per open vent per ignited module, with nothing stopping two
modules putting their own flame on the same vent — `HasFlames` only looked at one `Burning`. Up to three
vents per module, several modules alight, and each flame is four ParticleSystems plus a Light.

The cap is 4 and the reason is the renderer, not taste: `Assets/Settings/PC_RPAsset.asset:48` sets
`m_AdditionalLightsPerObjectLimit: 4`, so a fifth flame's light is dropped per object regardless. Four
is the most the pipeline can actually use, and it still leaves one fire its full three vents plus a
flame over. The number is a look-and-performance choice, marked abstract in the code; the light limit
it is derived from is not.

Openings go to the hottest fire first, ranked by the substance's `heatReleaseMW` — the same figure
`FlameScale` already uses, so two parts of the code do not disagree about which fire is bigger. Ties
break by ignition order, so the result is deterministic. A fire that gets no opening takes the next
free one, and failing that the pre-existing seep path, so it still shows as smoke rather than vanishing.
The allocator is plain C# (`FlameRation` in `FireVent.cs`) so it can be unit-tested.

## Flame look: soot, fade and a steeper heat curve are data, not new shader code (2026-12-20)

The shader already multiplies albedo by `(1 - 0.85 * soot)` and already has a blackbody ramp, six-way
lighting from Mantaflow-baked flipbooks, and a depth-based soft fade. None of that needed writing. The
flame simply never fed the soot channel — the fireball did, the vehicle fire did not — so flames stayed
lit to their tips instead of darkening into smoke.

So the fix was three data changes: feed soot, add the alpha fade the flame layer alone was missing
(smoke always had one), and steepen the heat curve, which was nearly flat for the first half of a
particle's life and lit the whole cone evenly.

All three curves are deliberately abstract and say so. The three-zone structure of a real large flame
is published, but the zone-height fractions and intermittency values were not reachable (McCaffrey's
report and the SFPE chapter both failed to fetch), and no public soot yield for diesel or rubber was
reachable either. So the curves are art direction with honest labels, not reproduced measurements, and
no source is cited for them.
