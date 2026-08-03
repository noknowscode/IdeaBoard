# HANDOFF — IdeaBoard end-to-end implementation

Updated: 2026-08-03 (afternoon)

## Where we are

Implemented the Idea Board spec package (`OneDrive…\AI-builds\IdeaTree\00–07*.md`) end to end as a working Uno Platform desktop app: clean-architecture solution (Domain / Application / Infrastructure / App), full lifecycle+direction+attention policy kernel with the canonical transition matrix, transactional SQLite persistence with revision-based optimistic concurrency, and an MVUX shell with Stage Board, Quick Capture, Focus workspace (resume panel + autosave + composers), Branch/Combine dialogs, Project Map (deterministic layout + bezier edges), and Timeline (date groups, event filters, paging). All primary flows verified at runtime via screenshots and synthesized input: capture → board card → focus → autosave → branch → map → timeline → restart persistence.

## Last verified state

- Build: pass, `net10.0-desktop`, Uno.Sdk 6.6.42, 0 errors (NU1903 resolved by pinning SQLitePCLRaw 2.1.12)
- Tests: 99/99 green (87 domain — full 49-cell lifecycle matrix, direction matrix, attention thresholds, cycle rejection, event language; 12 SQLite integration — atomicity, rollback, conflict, paging, archive)
- Runtime: verified by direct launch + PrintWindow screenshots (uno-app MCP not connected this session — session cwd was the spec folder). Capture dialog, focus workspace with "Saved" status, branch defaults (Exploring/Candidate), map nodes+edges, timeline ordering all confirmed. Data survived app restart.
- Git: `main`, last commit `dac2de0` (ToggleButton→Button fix), working tree clean except HANDOFF.md

## Next actions (in order)

1. Start next session **in `C:\Users\Platform006\IdeaBoard`** so `.mcp.json` loads and the uno-app MCP connects; relaunch via `uno_app_start` and re-verify flows with peer actions instead of synthesized clicks.
2. Fix small runtime glitches: stray accelerator tooltip ("Ctrl+N") near active view tab; Material primary purple should become the spec's project-accent families (tune `Styles/ColorPaletteOverride.xaml`); verify Ctrl+N/Ctrl+1-3 accelerators with a real keyboard (SendKeys modifier combos never arrived — likely injection artifact, unconfirmed).
3. M2 leftovers: undo toast + operation journal, recovery drafts, conflict dialog (Reload/Keep/Review — currently auto-reloads), Escape-restores-field-value while editing.
4. M4/M5 leftovers: map keyboard traversal (arrows/Home/Enter), Fit-on-project-change, dark + high-contrast theme dictionaries, command palette (Ctrl+K currently plain search box), window/session restoration, backup/export, packaging.
5. Consider adding the Design Gallery debug page (design brief §22) before visual polish.

## Open questions

- ToggleButton checked state rendered invisible under Material+WinUI resource mix — replaced with token-styled Buttons; worth a minimal repro to file upstream?
- Timeline event-kind filter currently reloads the take-window (no cursor paging); fine at current scale — revisit at Dataset D scale.
- Title garbling during verification was SendKeys racing window activation, not an app bug; confirm with human typing.

## Relaunch

```powershell
cd C:\Users\Platform006\IdeaBoard
dotnet build src\IdeaBoard.App -c Debug
# preferred: uno_app_start via uno-app MCP (session must start in this folder)
# fallback:  src\IdeaBoard.App\bin\Debug\net10.0-desktop\IdeaBoard.App.exe
dotnet test IdeaBoard.slnx   # 99 tests
```

Database: `%LOCALAPPDATA%\IdeaBoard\database\ideaboard.db` (WAL; delete folder for a clean first-run).
