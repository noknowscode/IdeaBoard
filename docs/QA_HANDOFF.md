# QA Handoff — session 4

Build under test: `main` @ `2f34e5f` · Uno.Sdk 6.6.42 / net10.0-desktop · 2026-08-11

This session closed four items from `docs/design-audit.md`: **H1** virtualization, **H2** responsive
breakpoints, **M6** reduced motion, **C2** dark theme. High contrast was dropped from scope by
decision — this is a personal app.

Everything below is scoped to those four changes plus regression risk around them. Sections cited as
`§n` refer to `06_ACCEPTANCE_AND_TEST_PLAN.md`.

---

## 1. Build and run

```powershell
cd "C:\Users\Platform006\OneDrive - Uno Platform\Desktop\unOS\AI-builds\IdeaBoard"
dotnet build src\IdeaBoard.App -c Debug
```

**Close the app before every rebuild.** A running instance locks the output DLLs and MSBuild spins
on an MSB3026 retry loop rather than failing fast.

Launch via `uno_app_start` (uno-app MCP) for a devserver-connected Debug session. A bare Debug exe
launched without a devserver keeps its window hidden — that is a known platform gotcha, not a bug in
this build. For a standalone run, use Release.

Do not run `dotnet test IdeaBoard.slnx` — it also builds the app and hits the same lock. Test the two
projects directly:

```powershell
dotnet test tests\IdeaBoard.Domain.Tests\IdeaBoard.Domain.Tests.csproj
dotnet test tests\IdeaBoard.Infrastructure.Tests\IdeaBoard.Infrastructure.Tests.csproj
```

Expected: **103 passed, 0 failed** (87 domain + 16 SQLite).

## 2. Test data and reset

All state lives in `%LOCALAPPDATA%\IdeaBoard\` — `database\`, `recovery\`, `backups\`, `session.json`.

- **Clean first run (Dataset A, §3):** delete the whole folder.
- **Reset only view/scope/filters/theme:** delete `session.json`.
- The current dev database holds ~4 ideas and 13 events. **Datasets B–F do not exist yet** — see
  §7 Coverage gaps.

`session.json` now carries a `Theme` field. Files written before this session lack it; that is
expected and deserializes to null, meaning "follow the OS".

## 3. Already verified — do not redo

Verified by me at runtime (uno-app MCP, screenshots plus synthesized input), window at **1008 px**:

- Board renders through `ItemsRepeater` in all 7 lanes; cards, previews, NEXT blocks, empty-lane
  meaning lines all intact
- Timeline realizes 6 of 13 rows while the pinned header reports 13 — virtualization confirmed live
- Hero dek reflows under the headline and left-aligns; Focus opens at 60% of window width
- Dark theme across board, focus panel, idea map (including drafting grid and edge layer), and the
  retemplated capture dialog
- Light ⇄ dark round-trip restores the authored light palette exactly
- Theme persists across a process restart
- Debug and Release both build at 0 warnings

## 4. Test scripts

### QA-1 · Responsive width bands (H2) — highest priority

The two breakpoint groups are **independent**: the hero reflows at 1180, Focus steps at 960 / 1080 /
1360. Only the 1008 px column below was exercised; **every other width is untested.**

Resize the window to each width, then open any card to inspect Focus.

| Window width | Hero dek | Focus panel width |
|---|---|---|
| 1400 | right of headline | fixed 580 px |
| 1250 | right of headline | 46% (≈575 px) |
| 1150 | **under** headline, left-aligned | 46% (≈529 px) |
| 1000 | under headline, left-aligned | 60% (≈600 px) — *verified* |
| 900 | under headline, left-aligned | 100%, full surface |

Pass criteria:
- Hero headline and dek never overlap or clip at any width
- At 900 the scrim is fully covered; the `←` control in the Focus header is the only exit and it
  works (there is no scrim left to click)
- Board lanes stay horizontally scrollable at every width; no lane collapses to zero
- No layout jump or flicker when crossing a threshold

Note: `AdaptiveTrigger` measures **effective** pixels. At display scaling other than 100% the
thresholds land at different physical sizes — record your scaling factor when reporting.

### QA-2 · Dark theme coverage (C2)

Toggle with the ☾/☀ button at the right of the top chrome. The glyph names the theme you would
*get* by pressing it.

Verified already: board, focus panel, idea map, capture dialog. **Still to check in dark:**

- Timeline view — event cards, rail, date separators, kind glyphs (✶ → ⑂ ◆ ⇉)
- Command palette (Ctrl+K) — **expected to look wrong**, see Known issues
- Stage and direction flyouts (right-click a card; the Stage/Direction buttons in Focus)
- Branch composer and Combine dialogs
- Undo toast and error InfoBar
- Lineage list on the map
- Search box and project picker with content in them
- Empty states: delete the database and check first-run copy in dark

Pass criteria:
- No white-on-white or black-on-black anywhere
- No violet/purple Material chrome — if you see purple, a control is reading an unmapped Material
  role and that is a real bug worth reporting with a screenshot
- Accent dots remain distinguishable from each other and always sit beside their text eyebrow
- Every state cue survives grayscale (§12)

### QA-3 · Theme persistence and seeding

1. Toggle to dark → close → relaunch. **Expect: dark.**
2. Delete `session.json` with Windows set to light → launch. **Expect: light.**
3. Delete `session.json` with Windows set to dark → launch. **Expect: dark.**
4. Launch in dark and watch the first frame. **Expect: no white flash** — token brushes are
   repainted before the window shows.

Step 3 exercises `ThemeService.SystemDefault()`, which infers the OS theme from the shell foreground
colour. **This inference is untested** — it is the most likely thing to be wrong in QA-3.

### QA-4 · Reduced motion (M6)

The only motion in the app is a hover fade (120 ms) and a press fade (80 ms) on buttons.

```powershell
$env:IDEABOARD_FORCE_REDUCED_MOTION = "1"
```

Launch with that set: button hover/press should change **instantly** rather than fading, and every
state must still change — nothing may become invisible or stop responding.

Then test the real path: Windows Settings → Accessibility → Visual effects → **Animation effects
off**, relaunch, confirm the same behaviour with the env var unset. Only the forced path has been
verified; **whether `UISettings.AnimationsEnabled` reports correctly on this machine is untested.**

The setting is read once at startup by design — toggling it while the app runs is expected to do
nothing until relaunch.

### QA-5 · Virtualization regression (H1)

Structural change to both item paths, so re-exercise the interactions built on them:

- Click a card → Focus opens with the right idea
- Right-click a card → context flyout; change stage → card moves lanes, undo toast appears
- Drag a card between lanes → drops into the target lane
- Scroll a lane with more cards than fit → smooth, no blanking or duplicated cards
- Timeline: click an event → opens its idea; filter chips; **Load earlier** (now pinned below the
  scroll region, not at the end of the list — this placement is intentional)
- Switch Board → Map → Timeline → Board repeatedly; no stale or missing items

Card recycling artifacts (wrong preview image on a card, text from a different idea) would be the
signature failure of this change. Report immediately if seen.

## 5. Known issues — do not re-report

1. **Opening an idea appears to bump its `UpdatedAt`.** Reproduced twice: opening a card in Focus
   changes its date from e.g. "5 days ago" to today's time, and the header reads "Saved" with no
   edit made. Pre-existing, not introduced this session. Root cause not isolated. This is the top
   item in the next session's queue. If you can find a reliable repro, that is genuinely useful.
2. **Command palette (Ctrl+K) still wears Material selection chrome** — the last surface not on the
   token system. Known, low priority, tracked in `HANDOFF.md`.
3. **Ctrl-key shortcuts cannot be driven by synthesized input** on this host, so Ctrl+K / Ctrl+Z /
   Ctrl+1-2-3 have never been automated. They need a human at a real keyboard — that is QA work, not
   a defect.
4. **Lane width is a fixed 248 px.** Correct for the standard and compact bands, 12 px under the
   brief's 260–300 for ≥1360. Deliberate deferral, documented.
5. **`ColorPaletteOverride.json` is stale** (still the generator's violet seed) while the `.xaml`
   is hand-authored for both themes. The `.xaml` is the source of truth. Regenerating from the
   `.zip`/`.json` toolchain would destroy both palettes.
6. **Hidden window on bare Debug launch** — platform gotcha, see §1.

## 6. Out of scope this pass

- **High contrast** — dropped by decision. Do not file HC findings as bugs.
- Audit items **M1** (card accessible name), **M3** (selection state distinct from focus),
  **M4** (undo toast pause on hover/focus), **M5** (fixed 178 px map node height), **L1–L4**. All
  still open and expected to fail their §12 checks.
- Backup **restore** and Recovery Center — not implemented.
- Window bounds persistence — not implemented (view, scope, filters and theme do persist).

## 7. Coverage gaps — known risk, please weight testing here

- **Scale is entirely untested.** Virtualization, timeline paging and map legibility are implemented
  but only ever run against 4 ideas and 13 events. Acceptance (§4.3, §4.17) demands 1,000 ideas and
  10,000 events. **Dataset D does not exist.** Everything in QA-5 passing at current size is weak
  evidence.
- **Only one window width (1008) has been exercised.** QA-1 is where the risk concentrates.
- **`IdeaBoard.Application.Tests` is an empty project** — 759 lines of command and undo logic have
  no direct automated coverage. Anything touching undo, branch, or combine is only covered
  end-to-end by hand.
- **Datasets B, C, E, F do not exist** — so deep lineage, migration fixtures, and the accessibility
  edge cases (emoji, RTL, CJK, long unbroken strings) have never been run.
- 200% text scaling (§12) has not been checked against the new responsive states.

## 8. Reporting

Include: window width **and display scaling**, theme (light/dark), view, and whether
`IDEABOARD_FORCE_REDUCED_MOTION` was set. For visual issues attach a capture from
`tools\Capture-Window.ps1` — note its known failure mode, a `TRUE` return with a blank bitmap, so
sample the pixels before trusting a white screenshot.
