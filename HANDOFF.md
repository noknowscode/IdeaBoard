# HANDOFF — IdeaBoard end-to-end implementation

Updated: 2026-08-11 (session 4 "the four remaining audit blockers")

## Where we are

The four open items from `docs/design-audit.md` that the audit called blocking are done:
virtualization, responsive breakpoints, reduced motion, and a dark theme. High contrast was
explicitly dropped from scope — this is a personal app, not a shipped product. The app still
builds clean, still passes 103/103, and now runs light or dark with the choice persisted.

## Last verified state

- Build: Debug **and** Release, **0 warnings**, Uno.Sdk 6.6.42 / net10.0-desktop
- Tests: **103/103** (87 domain, 16 SQLite integration)
- Runtime (uno-app MCP, screenshots + synthesized input, window at 1008px):
  - Board renders through `ItemsRepeater` in all 7 lanes; timeline realizes 6 of 13 rows
    (virtualization confirmed, not assumed)
  - Hero dek reflows under the headline; Focus opens at 60% of the window (compact band)
  - Dark theme verified across board, focus panel, idea map (edges + drafting grid), and the
    retemplated capture dialog; round-trip back to light restores the authored palette
  - Theme survives a restart via `session.json`
- Git: `main` @ `91bb699`, clean apart from the untracked `00_`–`07_` spec docs

## What changed this session

| Audit item | Commit | Approach |
|---|---|---|
| H1 virtualization | `10bca78` | `ItemsRepeater` + `StackLayout` as the ScrollViewer's **direct** child |
| H2 responsive | `a5fe007` | Two independent `AdaptiveTrigger` groups; Focus sized by column |
| M6 reduced motion | `aeaebc6` | Two duration tokens, zeroed at startup |
| C2 dark theme | `91bb699` | Runtime mutation of shared brush instances |

### Decisions worth defending

**Dark theme switches by mutating `SolidColorBrush.Color` on the shared instances, not by
ThemeDictionaries/ThemeResource.** Every consumer in this app already resolves to the same brush
instance — XAML `StaticResource`, the `Token(key)` helpers, `AccentBrushes`, the map's edge layer —
so one Color assignment repaints everything live. This is also *why* the tokens were put in a flat
root-level dictionary in the first place: custom keys inside ThemeDictionaries resolve unreliably on
Uno, and DataTemplates never receive `ThemeResource`.
**Tradeoff:** the `IdeaBoard.*.Color` resources are seeds, not live values — they keep their light
value after a switch. Nothing may consume a `.Color` key at render time; always go through `.Brush`.

**The dark palette is measured, not inverted.** Ink tiers clear AA on all four dark surfaces
(16.0 / 8.9 / 5.6 → 13.2 / 7.3 / 4.6). Accents keep hue, drop ~18% saturation, and were solved to
preserve the light theme's *order* of loudness compressed into 3.4–5.8:1 — matching light's exact
ratios renders the quiet accents muddy on a dark ground. Borders and card lift land within 0.02 of
light's. The solver is in the session scratchpad; the reasoning is in `ThemeService`'s doc comment.

**A virtualizing repeater must be the ScrollViewer's direct child.** Both views wrapped theirs in a
`StackPanel`, which hands it infinite height and silently defeats virtualization while looking
correct. Timeline's context line and Load earlier moved outside the scroll region as a consequence.

## Found but NOT fixed — needs a look

**Opening an idea appears to bump its `UpdatedAt`.** Observed twice, reproducibly: opening
"Styled dialog check" in the Focus panel changed its card date from "5 days ago" to today's time,
and the panel header read "Saved" without any edit. Root cause not isolated — `SaveAsync` *does*
guard on `_dirty`, and `Bind` sets `_dirty = false` after populating, so something else is either
setting `_dirty` or writing on open. This is pre-existing (untouched by this session's work) and it
corrupts the "last updated" signal the whole continuity concept rests on — the hero insight is
computed from it. Worth fixing before anything else cosmetic.

## Next actions (in order)

1. The `UpdatedAt`-on-open bug above.
2. Real-keyboard pass: Ctrl+K palette, Ctrl+Z undo, Ctrl+1/2/3, and the §10 keyboard-only script.
   Synthesized modifiers still do not route to `InputKeyboardSource`.
3. `IdeaBoard.Application.Tests` is an **empty project** — the command + undo layer (759 lines)
   has no direct coverage. Largest untested surface in the app.
4. Seed a Dataset D. Virtualization, timeline paging and map legibility are now *implemented* but
   only verified at 4-idea scale; the acceptance criteria are 1,000 ideas / 10,000 events.
5. Remaining audit items: M1 (card accessible name), M3 (selection state), M4 (toast pause on
   hover), M5 (fixed 178px map node height), L1–L4.
6. Backup **restore** flow + Recovery Center (backups already write to
   `%LOCALAPPDATA%\IdeaBoard\backups\<timestamp>\`).
7. Lane width is still a fixed 248px. Valid for the standard/compact bands, 12px under the brief's
   260–300 for wide. Deliberately left: it lives inside a DataTemplate where a `StaticResource`
   cannot be re-resolved, so it would need the same runtime-mutation trick as the theme.

## Open questions

- The `00_`–`07_` spec docs are still untracked, three sessions running. Commit or exclude?
- Undo stack is in-memory; the spec's durable `operation_journal` is deferred. Does first release
  need undo to survive restart?
- Timeline paging is take-window based; switch to a seq cursor at Dataset D scale.
- Theme currently seeds from the OS only on first run, then follows the persisted choice. Should it
  keep following the OS until explicitly toggled?

## Relaunch

```powershell
cd "C:\Users\Platform006\OneDrive - Uno Platform\Desktop\unOS\AI-builds\IdeaBoard"
dotnet test tests\IdeaBoard.Domain.Tests\IdeaBoard.Domain.Tests.csproj
dotnet test tests\IdeaBoard.Infrastructure.Tests\IdeaBoard.Infrastructure.Tests.csproj
dotnet build src\IdeaBoard.App -c Debug
# preferred: uno_app_start via uno-app MCP
```

Note: the project lives **inside OneDrive** by decision (2026-08-11) — do not "fix" the path.
Earlier handoffs pointed at `C:\Users\Platform006\IdeaBoard`, which does not exist.

Close the running app before building: it locks the output DLLs and MSBuild spins on an MSB3026
retry loop. `dotnet test IdeaBoard.slnx` also builds the app, so test the two projects directly.

Reduced motion is testable without touching OS settings:
`IDEABOARD_FORCE_REDUCED_MOTION=1`.

Screenshots: `tools\Capture-Window.ps1` (PrintWindow + PW_RENDERFULLCONTENT). Note the Aware
gotcha — a TRUE return can still hand back a blank bitmap; sample the pixels.

Data: `%LOCALAPPDATA%\IdeaBoard\` (database\, recovery\, backups\, session.json).
Delete the folder for a clean first-run. `session.json` now carries the theme.
