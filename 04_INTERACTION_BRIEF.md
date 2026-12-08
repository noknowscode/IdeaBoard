# Interaction Brief

## 1. Interaction intent

The application should let users move quickly when a thought is fragile and slow down gracefully when an idea becomes complex. Every interaction must reinforce one of four outcomes:

- Capture before the thought disappears
- Reorient without reconstructing context
- Explore a direction without destroying its origin
- Understand how the idea changed over time

The interface should feel direct and spatial, but every operation must also have a non-spatial keyboard and assistive-technology path.

## 2. Input model

Support these input modes as peers:

- Mouse and trackpad
- Keyboard
- Touch where the desktop device provides it
- Screen reader and UI automation

Pointer-only gestures must not be the sole means of performing a domain action. Drag-and-drop is a convenience path for stage movement, not the underlying operation.

## 3. Global keyboard model

Recommended defaults, subject to collision testing on each desktop OS:

| Shortcut | Action |
|---|---|
| `Ctrl+N` | Open Quick Capture |
| `Ctrl+K` | Open command palette/search |
| `Ctrl+S` | Force-save current draft |
| `Ctrl+Z` | Undo most recent eligible operation |
| `Ctrl+Shift+Z` | Redo when supported |
| `Ctrl+1` | Board |
| `Ctrl+2` | Map |
| `Ctrl+3` | Timeline |
| `Ctrl+R` | Record progress for focused idea |
| `Ctrl+Shift+B` | Branch focused idea |
| `Escape` | Close topmost transient surface or cancel current local edit |
| `F6` | Cycle major regions: top bar, primary content, focus workspace, notifications |
| `Shift+F10` | Open context menu for focused card/node/event |
| `Enter` | Open selected idea or execute selected command |
| `Space` | Select/toggle focused filter or activate card according to control semantics |
| `Alt+Left` | Close focused workspace / navigate back |
| `Home` / `End` | First/last item in a list or lane where conventional |
| Arrow keys | Navigate within the current spatial/list context |

On macOS, map control-modifier conventions appropriately while preserving discoverability in menus and tooltips.

Keyboard shortcuts never fire while they would corrupt text entry. For example, plain letter shortcuts are not used globally.

## 4. Focus architecture

### Major focus regions

1. Top bar
2. Primary content view
3. Focus workspace, if open
4. Modal/dialog, if open
5. Global notification or recovery bar when actionable

### General rules

- Opening an overlay moves focus into it.
- Closing it returns focus to the invoking control if it still exists and is visible.
- If the invoking card is filtered out by the completed operation, focus returns to the nearest meaningful container: target lane, current project root, or view heading.
- Focus never moves merely because an item is hovered.
- Selection and focus are distinct.
- Modal dialogs trap focus; the non-modal Focus workspace does not behave as a modal trap on wide layouts, but `F6` provides predictable region movement.
- Full-surface Focus on compact layouts behaves as navigation and provides Back.

## 5. Startup and restoration

### Normal startup

1. Show the application frame immediately with a lightweight loading state.
2. Open database and apply required migrations.
3. Restore theme and accessibility preferences.
4. Restore the last primary view, project selector, filters, and window bounds if valid.
5. Load the first query projection for the active view.
6. Restore focused idea only when the user enabled session restoration and the idea still exists.
7. Place focus on the restored focus workspace title or the primary view heading; do not unexpectedly focus a destructive action.

### Migration startup

- Show explicit “Updating your Idea Board” state.
- Avoid indeterminate blank windows.
- If successful, continue normally and log the version change.
- If failed, open Recovery mode with Restore Backup, Retry, Open Data Location, and Export Diagnostics.

### Recovery draft startup

When unsaved recoverable drafts exist:

- Show a non-blocking recovery banner after the shell loads.
- Do not silently apply draft text over committed data.
- Offer Review, Restore All Safe Drafts, or Dismiss.
- Preserve dismissed drafts until explicit discard or retention expiry.

## 6. Primary view switching

### Board → Map or Timeline

- Switching view retains active attention filters.
- The shared Map/Timeline project selection persists independently from Board.
- If an idea is focused, it remains focused; the underlying view changes and selection is reflected when relevant.
- The new view restores its prior scroll/viewport state.
- Focus moves to the selected view tab only when the user activated it from the view switcher. Programmatic view changes move focus to the new view heading or relevant selected item.

### Map ↔ Timeline

- Project selector is synchronized.
- Selecting a project in either view changes the shared `SelectedProjectRootId`.
- Switching between them shows the same project family without requiring reselection.
- Event-type filters remain Timeline-specific; map zoom remains Map-specific.

### Transition

- Crossfade the main content with a restrained directional cue.
- Do not animate every card/node independently on each view switch.
- Under reduced motion, switch immediately and retain a visible selected-tab state.

## 7. Board interaction

### 7.1 Entering the board

- The board announces the number of visible ideas and active filters.
- Keyboard focus lands on the first visible lane heading or previously focused card.
- Horizontal scroll position is restored per session.

### 7.2 Card activation

Pointer:

- Single click selects and opens Focus unless the click targets a nested action.
- Right click opens context menu and also selects the card.
- Double click has no separate hidden behavior.

Keyboard:

- Arrow keys move among cards according to lane/list geometry.
- Enter opens Focus.
- Shift+F10 opens context menu.
- A stage-move command is available from the context menu and command palette.

### 7.3 Lane keyboard navigation

Recommended behavior:

- Up/Down: previous/next card within a lane.
- Left/Right from a card: nearest card in adjacent lane; if empty, lane heading.
- Home/End: first/last card in current lane.
- Ctrl+Left/Right while a card is selected: invoke move-to-previous/next valid stage after confirmation only when shortcut discoverability is adequate; otherwise reserve for viewport navigation.

Use a documented consistent algorithm for “nearest” based on rendered center position.

### 7.4 Attention filtering

- Filters are inclusive.
- Changes update the board, map, and timeline only where that shared filter is intended. If product scope keeps map/timeline independent, label controls accordingly and do not silently filter hidden branches.
- The first-release recommendation: Board attention filters affect Board only; Map/Timeline retain full project lineage and provide their own event/direction visibility controls.
- Filter changes do not alter stage or attention state.
- If the focused idea becomes hidden on Board, Focus remains open and an indicator says “Hidden by current Board filters.”
- Reset restores all attention states.

### 7.5 Filtered empty state

Show:

- “No ideas match Active + Paused.”
- Reset filters
- New Idea

Do not show the global first-run empty state.

## 8. Quick Capture

### 8.1 Open

Entry points:

- New Idea button
- `Ctrl+N`
- Empty-board action
- Command palette

Behavior:

- Open the compact dialog.
- Focus the title field.
- Preserve current Board/Map/Timeline context underneath.
- Do not require stage, project, tags, outcome, or next step.

### 8.2 Input

- Title is required after trimming whitespace.
- Seed note is optional.
- Enter in title captures when valid.
- Shift+Enter is ignored in a single-line title.
- Escape closes after discarding only the current unsaved dialog input; when non-empty, optionally retain it in-memory for the next open within the session, but do not surprise the user across restarts.
- Paste plain text normally; do not parse URLs or create references automatically in first release.

### 8.3 Commit

On submit:

1. Disable duplicate submission.
2. Show inline submitting state.
3. Create idea in `Captured`, root direction `Active`.
4. Create Capture event in same transaction.
5. Add the committed idea to live projections.
6. Close dialog.
7. Animate the card into Captured if Board is visible.
8. Open Focus to the new idea by default, with title selected or summary field ready.
9. Announce “Captured [title]. Opened idea workspace.”

### 8.4 Failure

- Keep entered text.
- Re-enable submit.
- Show an inline actionable error and Retry.
- Store a recovery draft if the failure persists.
- Escape may close, but warn that the content is retained in Recovery when applicable.

## 9. Focus workspace

### 9.1 Open

Entry points:

- Card
- Map node
- Timeline event
- Search result
- Deep link
- Branch success

Behavior:

- Set selected idea ID.
- Load committed idea, lineage summary, recent history, and references.
- Display skeleton only if retrieval is not immediate.
- On wide layouts, reveal from right and retain underlying selection.
- On compact layouts, navigate to full-surface Focus.
- Move focus to the title heading, unless invocation came from a precise timeline event, in which case focus the highlighted history entry after loading.

### 9.2 Close

- Save or queue current valid draft.
- If save succeeds, close and restore invoking focus.
- If save is pending but safely persisted as a recovery draft, allow close and show save/recovery status.
- If there is a validation or conflict requiring a choice, keep workspace open and move focus to the issue.
- Escape first cancels local field edit/flyout; a subsequent Escape closes the workspace.

### 9.3 Resume behavior

Opening an idea should answer immediately:

- What is it?
- What was the intended outcome?
- What was I working on?
- Why did I make the last decision?
- What is the next step?

The Resume panel is not a generated summary in the first release. It is explicit user-authored continuity state supplemented by latest meaningful event metadata.

Provide `Resume work` as an optional action when a concrete next step exists:

- Focuses the Next Step field or opens the most recent prototype/reference.
- Records no event merely for opening.
- When the idea is Paused, ask whether to resume into the previous active stage or keep Paused while reviewing.
- When Dormant, opening does not automatically clear dormancy; a meaningful edit/progress event updates activity and causes derived state to become Active.

## 10. Editing and autosave

### 10.1 Editable fields

- Title
- Summary
- Intended outcome
- Last worked on
- Last decision
- Next step

### 10.2 Editing rules

- Click or keyboard Enter on an editable surface enters edit mode.
- Title is required; other fields may be empty.
- Updates affect local draft state immediately.
- Debounce save after an idle interval.
- Save on focus loss, workspace close, `Ctrl+S`, or command that depends on the current text.
- Escape while editing restores the last committed value for that field.
- Undo after commit reverses the application operation, not individual text keystrokes.

### 10.3 Save feedback

States:

- `Editing`: local draft differs from committed state.
- `Saving`: transaction in progress.
- `Saved`: commit confirmed; displayed briefly.
- `Save failed`: draft retained, persistent Retry.
- `Conflict`: committed revision changed unexpectedly.

Do not claim Saved before repository confirmation.

### 10.4 Conflict

When a revision conflict occurs:

- Stop automatic retry.
- Preserve user draft.
- Present:
  - Reload latest
  - Keep my draft as a new revision after review
  - Compare fields
- Show which fields differ.
- Never silently overwrite newer data.

## 11. Recording progress and decisions

Freeform fields describe current continuity. Dedicated composers create meaningful historical events.

### 11.1 Record progress

Entry points:

- Focus action
- `Ctrl+R`
- Command palette

Fields:

- What changed? required
- What did you learn? optional
- New next step? optional

Commit:

- Add Progress event.
- Update Last Worked On from the progress text or explicit field.
- Update Next Step if supplied.
- Update meaningful activity timestamp.
- Clear derived Dormant state.
- Show Undo when safe.

### 11.2 Record decision

Fields:

- Decision, required
- Rationale, encouraged
- Alternatives considered, optional
- Update intended outcome, optional

Commit:

- Add Decision event.
- Update Last Decision.
- Optionally update Intended Outcome.
- Record one operation ID so undo reverses the coherent change.

Discarded approaches should be written in rationale or represented as Rejected branches when they had independent exploration.

## 12. Lifecycle stage transitions

### 12.1 Entry points

- Stage picker in Focus
- Card context menu
- Drag-and-drop
- Keyboard command
- Command palette
- Optional lane quick action

All invoke the same application command and policy.

### 12.2 Stage picker

- Display all valid target stages.
- Current stage is selected and non-actionable.
- Invalid transitions are either hidden or disabled with an explanation; prefer disabled when teaching the model is useful.
- Selecting Paused asks for a short reason only if the user has not already provided one in Last Decision/Last Worked On. Keep reason optional to avoid friction.
- Selecting Completed prompts for an optional outcome note and next destination; completion remains possible without ceremonial form filling.

### 12.3 Drag-and-drop

#### Begin

- Pointer press on card body selects it.
- Drag starts only after movement threshold or on explicit drag handle to prevent accidental drags while opening.
- Source card leaves a placeholder.
- Drag preview includes title and current stage.

#### During

- Valid lane highlights.
- Invalid lane communicates unavailable cursor and accessible help.
- Horizontal board auto-scrolls near edges at a bounded speed.
- Escape cancels.
- Do not open Focus during a drag.

#### Drop

1. Resolve target stage.
2. Validate transition.
3. Execute command.
4. If commit succeeds, animate card settling and announce old/new stage.
5. If commit fails, animate or immediately return to source, focus the card, and show Retry.

The StageChanged event is created only after successful commit.

### 12.4 Keyboard move

From card context menu or command palette:

- Choose `Move to stage…`.
- Focus a list of valid stages.
- Confirm with Enter.
- Return focus to the moved card in its new lane when visible.

## 13. Pause, resume, complete, and reopen

### Pause

- Sets lifecycle stage to Paused.
- Stores previous active stage in event payload or dedicated state for suggested resume target.
- Optional pause rationale updates Last Decision or creates Pause event detail.
- Paused card remains interactive.

### Resume

- Default target is the last active stage before pause.
- User can choose another valid active stage.
- Creates Resume event including Paused → target.
- Updates meaningful activity.

### Complete

- Sets Completed.
- Creates Completion event with optional outcome.
- Keeps branch history and references.
- Removes explicit next step only after user confirms or preserves it as a post-completion follow-up field; first-release recommendation is to preserve it but visually relabel as `Follow-up` when non-empty.

### Reopen

- Available from Completed.
- User chooses target active stage; default is prior active stage.
- Creates Reopened event with rationale optional.
- Does not delete the Completion event.

## 14. Branching

### 14.1 Entry points

- Branch action in Focus
- Context menu on card/node
- `Ctrl+Shift+B`
- Map node action
- Command palette

### 14.2 Composer

- Show source title and branch path.
- Require new branch title.
- Optional intent/hypothesis.
- Optional inheritance toggles.
- Default direction Candidate.
- Default stage Exploring, unless product policy chooses Captured. Recommended: Exploring because branching implies deliberate exploration.

Inheritance copies current values; it does not create live-linked fields.

### 14.3 Validation

- Source must exist and not be archived.
- Title must be valid.
- New ID must be unique.
- Parent relation must not create a cycle.
- Source may have any number of child branches.

### 14.4 Commit

Atomic operation:

1. Create branch idea.
2. Create Branch relation from source to branch.
3. Create branch-origin event on new idea.
4. Create Branched event on source.
5. Copy selected references as new reference links or duplicated managed-reference records without duplicating physical files unnecessarily.
6. Update query projections.

### 14.5 Post-commit behavior

Invocation from Focus:

- Animate lineage cue.
- Open the new branch in Focus.
- Focus title or intent.
- Provide Undo toast.

Invocation from Map:

- Keep map visible long enough to show the branch forming.
- Select new node.
- Open Focus after animation only if the user selected “Create and open”; otherwise remain on map.

Screen reader announcement:

> Created candidate branch [new title] from [source title], in Exploring.

## 15. Direction states

### Candidate → Active

- Available from Focus, Map node menu, and lineage list.
- May prompt when another branch is Active only if product policy limits active directions.
- Creates DirectionChanged event.
- Active-path visual updates across map and lineage.

### Candidate/Active → Rejected

- Ask for optional rationale.
- Do not use destructive confirmation language.
- Creates Rejected event.
- Branch remains visible and searchable.
- If branch is focused, Focus remains open.

### Rejected → Candidate/Active

- Label `Reconsider direction` or `Restore as candidate`.
- Creates DirectionChanged event with optional rationale.
- No historical events are removed.

## 16. Combining branches

### 16.1 Intent

Combine means insight or work from one branch is incorporated into another while both histories remain. It is not a structural merge, reparent, or delete.

### 16.2 Entry points

- Focus overflow: Combine into…
- Map node context menu
- Lineage panel

### 16.3 Destination selection

- Default scope is ideas in the same project family.
- Prevent source = destination.
- Prevent duplicate active CombinedInto relation.
- Clearly identify root, parent, sibling, and descendant destinations.
- Combining into a descendant is allowed only if product policy deems it meaningful; otherwise explain why disabled.

### 16.4 Composer

Require a concise rationale such as:

> The scan-frame interaction from the playful branch will be used in the accessibility-first branch.

Optional:

- Copy selected references as links
- Mark source Paused
- Mark source Rejected

These options are separate explicit commands within the same transaction only if selected.

### 16.5 Commit and result

- Create CombinedInto relation.
- Create meaningful events on source and destination.
- Copy reference links if selected.
- Apply optional direction/stage change.
- Preserve both nodes.
- Update map cross-link and timeline.
- Announce completion and provide Undo when safe.

## 17. Project Map interaction

### 17.1 Project filter

- `All projects` shows project roots and manageable lineage summaries/clusters.
- Selecting a root isolates that root plus all descendants.
- Selection syncs with Timeline.
- Filter does not hide rejected or paused branches by default.
- When the current selected idea belongs to a different project, keep Focus open but do not force project selection unless the user chooses `Show in Map`.

### 17.2 Pointer behavior

- Click empty space: clear map selection but do not close Focus automatically.
- Drag empty space: pan.
- Wheel/trackpad: scroll normally unless Ctrl/Cmd modifier indicates zoom; support platform convention.
- Pinch: zoom around gesture center where available.
- Click node: select and open Focus, or single-select then Enter/double-action depending on usability testing. Recommended consistency with Board: single click opens Focus while also selecting.
- Right click node: context menu.
- Hover node: emphasize immediate parent/children and show compact tooltip only when needed.

### 17.3 Keyboard behavior

- Tab enters map toolbar and then selected/root node.
- Left: parent.
- Right: first child or open child chooser when multiple.
- Up/Down: previous/next sibling.
- Home: root.
- Enter: open Focus.
- Shift+F10: node menu.
- `+`/`-`: zoom when focus is in map surface and not text input.
- `0`: fit current project.

When no spatial neighbor exists, retain focus and announce boundary.

### 17.4 Pan/zoom

- Zoom range should prevent unreadable extremes, for example 50–180%, validated through testing.
- Fit computes content bounds with padding.
- Center Selected keeps selected node visible and focused.
- Changing project defaults to the saved viewport for that project or Fit if none exists.
- Reduced motion jumps directly.

### 17.5 Map updates

When a stage or direction changes:

- Node stays in the same lineage position.
- Visual treatment updates.

When a branch is added:

- Recompute affected subtree layout.
- Preserve viewport around source/new node.
- Animate only changed paths/nodes.

When a combine link is added:

- No tree relayout unless routing requires small adjustment.
- Draw cross-link and emphasize endpoints briefly.

### 17.6 Equivalent lineage list

Every node and relationship is accessible through a hierarchical list:

- Root
- Children recursively
- Direction and stage labels
- Combine links in a separate “Combined with” group
- Same actions as map context menu

Switching list/map preserves selected idea.

## 18. Timeline interaction

### 18.1 Project filter

Same shared selector as Map. A selected project includes all descendant branch events.

### 18.2 Event filters

Optional filter groups:

- Progress
- Decisions
- Stage changes
- Branches and combines
- References
- Archive/restore

Filters are inclusive. Current selection remains even if its event type becomes hidden; focus moves to the timeline heading and announces the new count.

### 18.3 Event activation

- Click/Enter opens the event's idea in Focus.
- Focus History section and highlight the event.
- If event references another idea, expose both source and destination links.
- Opening an event does not mutate its read status; no read/unread concept is needed.

### 18.4 Paging

- Load initial recent events.
- `Load earlier` button is preferred over invisible infinite scrolling for accessibility and orientation, though automatic prefetch may occur.
- Preserve scroll anchor when older events are inserted.
- Announce number of events loaded.

### 18.5 Live updates

New events created while Timeline is visible:

- If user is at the newest edge, insert and subtly highlight.
- If scrolled into history, show “1 new event” affordance without moving their viewport.

## 19. References and files

### Add link

- Validate URI syntax.
- Default display name from host/title where possible, but allow edit.
- Do not fetch remote metadata without explicit network/privacy policy.
- Commit reference and optional meaningful event.

### Add file

- Open native file picker.
- Choose managed copy or external link according to default, with clear option.
- For managed copy, show progress and allow cancel before commit.
- Commit reference only when copy succeeds.

### Open

- URL: confirm non-HTTP(S) schemes.
- File: launch through platform adapter.
- Missing: show Relocate, Remove Link, or Keep Missing.
- Failed launch: retain reference and show Retry/Open Folder where possible.

### Remove

- External reference: remove link only.
- Managed attachment: distinguish Remove Reference from Delete Managed File. When no other reference uses the file, deletion may move it to a recovery area before permanent cleanup.

## 20. Search and command palette

### Open

- `Ctrl+K` or search button.
- Focus query field.
- With empty query, show recent ideas and common commands.

### Query

- Debounce local search.
- Cancel obsolete queries.
- Group results.
- Match title first, then continuity/history/reference text.
- Show branch path and project root so duplicate titles are distinguishable.

### Navigation

- Up/Down moves result selection.
- Enter opens idea/executes command.
- Right arrow may reveal command alternatives only if discoverable; avoid complex nested command UI initially.
- Escape closes and returns focus.

### Commands

Examples:

- New idea
- Open Board/Map/Timeline
- Show current idea in Map
- Show project Timeline
- Move focused idea to…
- Branch focused idea
- Record progress
- Add reference
- Open Settings
- Backup now

All validation and feedback remain identical to visible UI actions.

## 21. Context menus

Context menu content changes by entity but follows a stable order:

1. Open
2. Resume / Record progress
3. Change stage
4. Branch / Combine
5. Direction state
6. Show in Map / Timeline
7. References
8. Archive
9. Delete, only where supported and separated visually

Do not expose every possible action on every card. Prefer the most relevant commands and route advanced actions into Focus.

## 22. Undo and redo interaction

### Undo toast

After an eligible operation:

- Show concise description: “Moved Digital Whiteboard to Building.”
- Provide Undo.
- Keep toast long enough for keyboard access.
- Pause timeout on hover/focus.
- Screen reader announces operation and Undo availability.

### Global shortcut

`Ctrl+Z` invokes the most recent eligible operation even when toast is gone, except while a text control owns native text undo. Clearly separate text-edit undo from application-operation undo.

A practical rule:

- While an editable text control has focus and local changes, native text undo wins.
- Otherwise application undo wins.

### Undo failure

- Keep current committed state.
- Show why operation is no longer reversible.
- Offer Open affected idea when useful.

## 23. Notifications and errors

Use the smallest surface appropriate to severity:

- Inline field error for validation
- Inline section error for reference/file operation
- Toast for successful reversible operation
- InfoBar/global error for persistence or migration issue
- Modal only when user choice is required before safely continuing

Error messages contain:

- What failed
- What was preserved
- What the user can do next

Example:

> The stage change could not be saved. The card was returned to Exploring. Retry or open Recovery to inspect the storage error.

Avoid generic “Something went wrong.”

## 24. Archive and delete

### Archive

- Removes idea/project from normal Board views but preserves data.
- Root archive should include descendants as one project archive operation, or require an explicit choice.
- Archived ideas remain searchable when Archive filter is enabled.
- Restore preserves lineage and history.

### Delete

First-release recommendation: support permanent deletion only from Recovery/Archive management, not routine card menus.

Before deletion:

- Explain descendants affected.
- Explain managed attachment deletion.
- External files are never deleted.
- Require typed confirmation for deleting a project family with descendants only if deletion is truly necessary.
- Create backup/recovery retention where policy permits.

## 25. Window and session behavior

- Persist valid window size and position; constrain restored bounds to available displays.
- Save primary view, project selection, filters, board scroll, timeline scroll anchor, and map viewport as session preferences.
- Do not persist open transient context menus/dialogs.
- Focus workspace restoration is optional and configurable.
- On app deactivation, flush safe drafts and journal state without blocking indefinitely.
- On shutdown failure, recovery drafts protect unsaved text.

## 26. Motion choreography

### Focus open/close

- Open: underlying selected card/node stays selected; scrim fades; workspace moves from right 16–24 px plus fade rather than traveling across the entire window.
- Close: reverse; restore focus after animation completion or immediately under reduced motion.

### Stage move

- Drag: card tracks pointer.
- Commit: target gap opens, card settles, source gap closes.
- Keyboard: source card lifts subtly, travels toward target lane, settles; if target is offscreen, scroll first or use a fade/placement cue rather than a long journey.

### Branch

- Source emphasizes.
- Connection grows outward.
- New branch fades/scales from 98% to 100% without bounce.
- Map recenters only enough to include both nodes.

### Project filter

- Non-selected families fade.
- Selected family recenters and reaches normal emphasis.
- Avoid zooming from extreme scale.

### Timeline event creation

- New event inserts with short fade and background emphasis that decays.
- No celebratory animation.

## 27. Reduced-motion behavior

When system or app preference requests reduced motion:

- Remove spatial slide/scale transitions.
- Use immediate state change or ≤120 ms opacity change.
- Do not animate auto-scroll, map recenter, zoom, line drawing, or card travel.
- Preserve insertion indicators, selection, and textual announcements.
- Do not use pulsing loading indicators; prefer progress ring or static “Saving…” text.

## 28. Screen-reader interaction notes

### Card

Announce title, stage, attention/direction state, next-step cue, position within lane, and available actions.

### Lane

Announce stage name, idea count, and whether it is a valid drop/move destination when using keyboard move UI.

### Map node

Announce:

- Title
- Root/branch
- Stage
- Direction state
- Parent
- Number of child branches
- Selected/on active path

### Timeline event

Announce timestamp, event kind, idea title, event title/detail, and related source/destination when applicable.

### Dynamic changes

Use polite live regions for:

- Filter result count
- Save success/failure
- Stage move
- Branch/combine success
- Undo result
- New events available

Use assertive announcement only for data-loss risk or blocking failure.

## 29. Failure and recovery scenarios

### Database temporarily locked

- Retry with bounded backoff.
- Keep draft/operation visible.
- After threshold, show persistent Retry and Recovery.

### Disk full

- Stop claiming saves.
- Preserve in-memory draft and attempt small recovery-draft strategy only when safe.
- Explain disk space requirement and data location.
- Do not continue accepting large managed attachments.

### Read-only data directory

- Enter read-only mode.
- Board/Map/Timeline remain browsable.
- Editing controls show why disabled.
- Offer Select New Data Location or Export.

### Corrupt database

- Do not repeatedly mutate it.
- Create safe copy for diagnostics.
- Offer last valid backup and recovery options.

### Missing external file

- Mark only that reference missing.
- Do not treat idea as failed.

### Map layout exception

- Fall back to lineage list.
- Preserve project selection and node actions.
- Offer Retry.

### Unexpected idea deletion/not found

- Close stale Focus projection after showing “This idea is no longer available.”
- Refresh views.
- Restore focus to relevant view heading.

## 30. Interaction acceptance questions

For every flow, reviewers should be able to answer:

- What object is currently selected?
- What has keyboard focus?
- Is there an unsaved draft?
- Has the domain operation committed?
- What changed in history?
- Can the operation be undone?
- What happens if persistence fails here?
- What does a screen reader announce?
- What happens with reduced motion?
- Where does focus return after closing?

A flow is incomplete when any answer depends on implementation accident rather than documented behavior.
