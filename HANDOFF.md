# HANDOFF — IdeaBoard end-to-end implementation

Updated: 2026-08-06 (session 3 "working state for daily use")

## Where we are

The app is in daily-usable shape: it builds clean, persists to SQLite across restarts, and runs
as a standalone Release exe. This session was a verification pass plus one design fix — every
transient surface (dialogs, flyouts, toasts, fields, pickers) was still wearing stock
Material/WinUI chrome while the board behind it used the Idea Board tokens, so opening a modal
read as leaving the app. All of those now use the token system via a new
`Styles/IdeaBoardSurfaces.xaml`.

## Last verified state

- Build: Debug + Release publish (`publish\win-x64`), **0 warnings**, Uno.Sdk 6.6.42 / net10.0-desktop
- Tests: **103/103** (87 domain, 16 SQLite integration)
- Persistence: verified by capturing an idea, killing the process, relaunching — idea and count
  survived; session state (view + project scope) restored. Release exe reads the same data the
  Debug build wrote.
- Runtime (screenshots + synthesized input): capture dialog → commit → focus panel opens "Saved";
  stage change via MenuFlyout → undo toast with Undo action; branch composer (fields, checkboxes,
  picker); Stage board / Idea map / Timeline all render with live data
- Release smoke: standalone exe (no devserver) shows a real window and restores view + 13 events.
  Takes ~15s to first paint on a cold start — it is not hung.
- Git: `main` @ `a283e51`, clean apart from the untracked `00_`–`07_` spec docs

## Validated platform findings (already folded into ~/.claude/rules/uno-scaffolding.md)

- An implicit `Style TargetType="ContentDialog"` never applies to a ContentDialog **subclass** —
  implicit styles match on exact type. Key the style, assign at construction (`DialogStyle.Styled()`).
- ContentDialog's panel radius and button chrome cannot be reached from a Style; retemplate against
  the live part names. `ButtonsVisibilityStates` does not hide the button parts in a hand-written
  template — bind each button's `Visibility` to its own `*ButtonText`.
- `MenuFlyoutItem` **does** invoke via synthesized pointer clicks (supersedes the session-2 note).
  Modifier chords (Ctrl+K) still do not route to `InputKeyboardSource`.
- Entering Hot Design permanently breaks `uno_app_get_screenshot` for that process (0-byte
  captures); visual tree and peer actions keep working. Relaunch to restore.

## Next actions (in order)

1. Real-keyboard pass: Ctrl+K palette, Ctrl+Z undo, Ctrl+1/2/3, and the §10 keyboard-only script
   (Tab/F6 order, Escape layering, flyout arrows). Synthesized modifiers cannot cover these.
2. Command palette internals: the `ListView` items are still Material selection chrome — the last
   surface not on the token system. Low priority (the palette only opens on Ctrl+K).
3. Window-bounds persistence (view/project/filters already restore; bounds skipped due to the
   `MoveAndResize` no-op gotcha — use `AppWindow.Resize`).
4. Dark + high-contrast theme dictionaries (light-only today; tokens and the new surfaces
   dictionary are both plain root-level by design — decide theme strategy before wiring `ThemeResource`).
5. Reduced-motion pass + the design brief §19 motion choreography (currently minimal motion).
6. Backup **restore** flow + Recovery Center surface (backups write to
   `%LOCALAPPDATA%\IdeaBoard\backups\<timestamp>\`).

## Open questions

- Undo stack is in-memory (session-scoped) — the spec's durable `operation_journal` table is
  deferred. Decide whether first release needs undo to survive restart.
- The `00_`–`07_` spec docs are still untracked. Commit them into the repo or keep them out?
- Timeline paging is take-window based; switch to seq-cursor `Load earlier` at Dataset D scale.

## Relaunch

```powershell
cd C:\Users\Platform006\IdeaBoard
dotnet test tests\IdeaBoard.Domain.Tests\IdeaBoard.Domain.Tests.csproj
dotnet test tests\IdeaBoard.Infrastructure.Tests\IdeaBoard.Infrastructure.Tests.csproj
dotnet build src\IdeaBoard.App -c Debug
# preferred: uno_app_start via uno-app MCP
# daily driver: publish\win-x64\IdeaBoard.App.exe
```

Note: `dotnet test IdeaBoard.slnx` also builds `IdeaBoard.App`, which hangs on an MSB3027 retry
loop while the app is running. Close the app first, or test the two test projects directly.

Screenshots of the running window: `tools\Capture-Window.ps1` (PrintWindow + PW_RENDERFULLCONTENT;
occlusion-proof, unlike gdigrab against a GL-composited Skia window).

Data: `%LOCALAPPDATA%\IdeaBoard\` (database\, recovery\, backups\, session.json).
Delete the folder for a clean first-run.
