# Design audit — IdeaBoard shell

Date: 2026-08-04 · Build: `e5001e3` + accent-bar removal · Surfaces: Stage board, Idea map, Timeline, Focus workspace

Audited against this project's own standards — `03_DESIGN_BRIEF` §23 (visual acceptance), `06_ACCEPTANCE_AND_TEST_PLAN` §12 (accessibility visual checks) and §18 (release blockers) — plus WCAG 2.1 AA. Contrast figures are computed, not estimated.

## Anti-patterns verdict: **pass**

No AI-generated tells remain. Checked specifically for: colored/highlighted left borders on containers (**removed this pass**), glossy gradients, generic 3D, decorative flourishes, TLDR/metric hero rows, identical card grids, gradient text, glassmorphism. None present.

What makes it read as designed rather than templated: the editorial hero with asymmetric headline/dek, lanes with hairline rules instead of filled wells, a restrained two-channel colour system, and one filled action per view. The signature NEXT block is a real idea, not decoration.

## Resolved since this audit was written

- **C1 — contrast.** Ink tiers re-cut and re-measured: `Ink #1A1A18` (17.4 / 16.0 / 15.8), `InkSecondary #54544E` (7.6 / 7.0 / 6.9), `InkMuted #70706A` (4.98 / 4.57 / 4.52) against Surface / Canvas / SurfaceSubtle. All clear AA. `SurfaceSubtle` moved `#F3F1EB → #F5F4EF` so the NEXT block clears too. Hierarchy now comes from the gap between tiers rather than fading the quiet tier below legibility.
- **M2 — timeline markers.** Each rail marker renders its event-kind glyph in a ringed node (✶ capture, → stage change, ⑂ branch, ◆ decision, ⇉ combine), so kinds are distinguishable in grayscale.

- **C2 — dark theme.** Added, designed against the dark surfaces rather than inverted: warm charcoal
  keeping the light theme's R>G>B paper warmth, ink tiers clearing AA on all four surfaces
  (16.0 / 8.9 / 5.6 down to 13.2 / 7.3 / 4.6), accents hue-preserved and desaturated ~18%, solved to
  hold light's *order* of loudness compressed into 3.4–5.8:1. Borders and card lift track light's
  within 0.02. Switching mutates the shared brush instances rather than using ThemeDictionaries, so
  it repaints live; Material's Dark block was remapped off the generator's violet. High contrast was
  explicitly dropped from scope — this is a personal app.
- **H1 — virtualization.** Lane card lists and the timeline are now `ItemsRepeater` + `StackLayout`
  directly under their ScrollViewer. The `StackPanel` wrappers that were there handed the repeaters
  infinite height, which is the shape that silently defeats virtualization. Verified live: 6 of 13
  timeline rows realized. Bounded lists (7 lanes, lineage, references, 30-event history) stay
  `ItemsControl` by design.
- **H2 — responsive breakpoints.** Two independent `AdaptiveTrigger` groups: the hero reflows at
  1180, Focus steps at the brief's 960 / 1080 / 1360. Focus is sized by its column so the bands can
  express the brief's percentages (100% / 60% / 46% / 580px).
- **M6 — reduced motion.** The two button durations became tokens; startup zeroes them when Windows
  asks for reduced motion, so state cues still land, instantly. `IDEABOARD_FORCE_REDUCED_MOTION`
  makes the path testable without changing an OS accessibility setting.

Remaining open: M1, M3–M5, L1–L4. C2's high-contrast half is out of scope by decision.

## Executive summary

| Severity | Count |
|---|---|
| Critical | 2 |
| High | 2 |
| Medium | 6 |
| Low | 4 |

**Top three, in order** *(all three resolved — see "Resolved" above; the table and detail sections
below are kept as the original 2026-08-04 findings)*:

1. `InkMuted` fails AA on every surface it is used on — and it carries most of the metadata in the app.
2. No dark or high-contrast theme exists at all.
3. Nothing is virtualized; the board and timeline materialize every item.

Items 1 and 2 are named release blockers in the test plan. Item 3 fails two explicit acceptance criteria.

---

## Critical

### C1 · `InkMuted` fails WCAG AA everywhere it appears
**Category** Accessibility · **WCAG** 1.4.3 Contrast (Minimum), AA
**Location** `Styles/IdeaBoardTokens.xaml` — `IdeaBoard.InkMuted` `#9B9B94`

Measured:

| On | Ratio | Required |
|---|---:|---:|
| Surface `#FFFFFF` | 2.80:1 | 4.5:1 |
| Canvas `#F6F5F1` | 2.56:1 | 4.5:1 |
| SurfaceSubtle `#F3F1EB` | 2.48:1 | 4.5:1 |

It is the foreground for every eyebrow (`ACTIVE`, `NEXT`, stage labels), card date and lineage footer, lane counts, timeline timestamps, the hero context line, and the capture pill subtitle. All are 11–11.5px, so the 3:1 large-text exemption does not apply.

**Impact** Metadata is unreadable for low-vision users and in bright ambient light. Test plan §18 lists unreadable state as a release blocker.

**Recommendation** Move `InkMuted` to `#767670` (4.57 / 4.19 / 4.05) or `#70706A` (4.98 / 4.57 / 4.41). `#70706A` clears 4.5:1 on Surface and Canvas and lands just under on the NEXT block; `#767670` is the minimum that reads as "quiet". Keep `InkSecondary #6E6E68` (5.13:1) as-is — it already passes.
**Command** `/normalize`

### C2 · No dark theme, no high-contrast theme
**Category** Theming · **Standard** Design brief §4.4, §4.5; test plan §12
**Location** `Styles/IdeaBoardTokens.xaml` — 0 `ThemeDictionaries`; all values light-only

Tokens live in a flat root dictionary (a deliberate choice to dodge a known Uno theme-dictionary bug), but no dark or HC variants were ever authored. Switching the OS to dark leaves the app fully light; high contrast leaves custom surfaces unstyled.

**Impact** Release blocker: "High-contrast state unreadable." Users on dark or HC get an unusable or jarring surface.
**Recommendation** Add `Dark` and `HighContrast` variants. Given the flat-dictionary constraint, drive them by swapping the merged dictionary at runtime from the existing ThemeService rather than by `ThemeResource`. Dark must be designed, not inverted — warm near-black canvas, borders visible without glowing, accents desaturated.
**Command** `/adapt`

---

## High

### H1 · No virtualization anywhere
**Category** Performance · **Standard** Acceptance §4.3 and §4.17
**Location** 18 `ItemsControl` instances across `StageBoardView.xaml`, `TimelineView.xaml`, `FocusPanel.xaml`, `ProjectMapView.xaml`; 0 `ItemsRepeater`/`ItemsStackPanel` in item paths

Acceptance requires the board to handle 1,000 ideas "without creating an unbounded visual tree" and the timeline to page/virtualize 10,000 events. `ItemsControl` materializes every item.

**Impact** At the Scale dataset this is a sustained freeze and unbounded memory — another named release blocker. Invisible at the current two-card scale, which is exactly why it needs fixing before it is felt.
**Recommendation** Swap lane card lists and the timeline event list to `ItemsRepeater` with a virtualizing layout. Keep `ItemsControl` for the bounded lists (lane rail = 7, lineage panel, references).
**Command** `/optimize`

### H2 · No responsive breakpoints
**Category** Responsive · **Standard** Design brief §8
**Location** 0 `AdaptiveTrigger` / `ResponsiveExtension` across all views

The brief defines four bands (≥1360, 1080–1359, 960–1079, <960) and requires the Focus workspace to become full-surface below ~960px. Today: Focus is a fixed 580px overlay, lanes fixed at 248px, and the hero's 720px headline plus 330px dek collide below roughly 1100px.

**Impact** Below ~1100px the hero overlaps; below 960px Focus consumes most of the window with no Back affordance. Minimum supported window is 960×640.
**Recommendation** Add `AdaptiveTrigger` VisualStates on the shell: hero dek moves under the headline below 1180px; Focus switches to full-surface with a Back control below 960px.
**Command** `/adapt`

---

## Medium

### M1 · Card accessible name is the title only
`StageBoardView.xaml` — `AutomationProperties.Name="{Binding Title}"` on both card and lane. Interaction brief §28 requires title, stage, attention/direction, next-step cue, and position within lane. Map nodes already build exactly this (`MapNodeItem.AccessibleDescription`) — copy that pattern. **`/harden`**

### M2 · Timeline lost its event-kind markers *(regression introduced in the visual pass)*
`TimelineView.xaml` renders no `Glyph`, and every rail dot is `Accent.Sage` regardless of kind. `ProjectionService` still computes the glyph. Design brief §14 requires distinct markers per event type; right now capture, decision, branch and combine are indistinguishable — by glyph *or* colour. **`/clarify`**

### M3 · Cards have no selection state
Only one `Selected` reference across board and map. Design brief §9 requires the open/selected card to carry a persistent accent edge or inset ring, distinct from the keyboard focus ring. Release blockers list "Focus and selection are visually distinct". **`/polish`**

### M4 · Undo toast does not pause on hover or focus
`MainPage.xaml.cs` — 8s `DispatcherTimer`, 0 `PointerEntered`/`GotFocus` handlers. Interaction brief §22 requires the timeout to pause while the pointer is over the toast or focus is inside it. **`/harden`**

### M5 · Map node height is fixed at 178px
`GraphLayoutService.NodeHeight` — content is eyebrow + 2-line title + 3-line summary + chip. At 150–200% text scaling this clips. Test plan §12 requires reflow at 200% with no clipping. **`/adapt`**

### M6 · No reduced-motion gate
0 references to `UISettings.AnimationsEnabled`. The pill hover/press storyboards are short opacity fades so impact is small today, but the brief requires every animation to have a reduced-motion path, and this becomes real as motion is added. **`/animate`**

---

## Low

- **L1** `ProgressRing` used without accompanying text in both board and timeline; component inventory §10 specifies "ProgressRing with text", never a spinner alone. **`/clarify`**
- **L2** `ProjectPicker.ItemsSource` is a `List<string>`; selection resolves by index, so two projects sharing a label would be ambiguous. Bind `ProjectChoice` objects. **`/harden`**
- **L3** `Accent.Sun #D2A04A` is 2.37:1 on white — acceptable for a 7px dot that is always paired with a text eyebrow, but it must never carry text or become the only signal.
- **L4** Hero headline has no `AutomationProperties.HeadingLevel`; screen readers get no document structure for the primary heading. **`/harden`**

---

## Systemic patterns

1. **One token carries most of the readability risk.** A single `InkMuted` fix resolves roughly a dozen surfaces at once — the token system is doing its job, the value is simply wrong.
2. **Scale-dependent gaps are invisible at demo size.** Virtualization, timeline paging and map legibility all pass by eye with two ideas and fail against Dataset D. They need a seeded dataset to be verifiable at all.
3. **Accessibility depth is uneven.** Map nodes are exemplary; board cards, the hero heading and the progress states lag well behind the same brief.

## Positive findings

- **No meaning by colour alone on cards** — every state has an uppercase text eyebrow alongside the accent dot, satisfying §23 and surviving grayscale.
- **Zero hardcoded hex in XAML.** Every colour resolves through the token dictionary; the only literals are two `Colors.White`/`Transparent` uses in code-behind.
- **Map nodes model the right accessibility depth** — title, root/branch, stage, direction, parent and child count in one description.
- **The lineage list is a genuine non-spatial equivalent** to the map, not an afterthought.
- **Editorial hero and hairline lane rules** give the app an identity that does not read as templated Material.

## Recommended order

1. **Now** — C1 `InkMuted` (one token, unblocks a release blocker), M2 timeline glyphs (regression, small fix).
2. **Next** — C2 dark + high contrast, H2 responsive breakpoints.
3. **Before scale testing** — H1 virtualization, M5 map node sizing, with a seeded Dataset D.
4. **Polish** — M1, M3, M4, M6, then the Low items.
