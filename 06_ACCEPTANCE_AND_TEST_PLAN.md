# Acceptance and Test Plan

## 1. Test strategy

The product's main risks are not limited to rendering. The test strategy must prove:

- Domain integrity across flexible, non-linear transitions
- Preservation of lineage and meaningful history
- Reliable autosave and recovery
- Identical outcomes across pointer, keyboard, menu, and command-palette paths
- Accessibility of spatial views
- Performance with realistic numbers of ideas and events
- Safe migration and packaging

Use a layered approach:

1. Domain unit tests
2. Application/use-case tests
3. Repository and migration integration tests
4. Presentation/MVUX state tests
5. Component and visual-state tests
6. Automated UI smoke tests where supported
7. Manual cross-platform, accessibility, and exploratory testing

UI automation must not be the only proof of business rules. The majority of transition behavior should be testable below the visual layer.

## 2. Test environments

At minimum, validate:

- Windows desktop development baseline
- Each additional release target on physical or representative virtual hardware
- Light and dark OS themes
- High-contrast environment where supported
- 100%, 150%, and 200% text/display scaling scenarios
- System reduced-motion on and off
- Mouse, trackpad, keyboard-only, and screen-reader paths
- Clean install, upgrade, and restored backup
- Offline operation
- Read-only and storage-failure simulations

Document exact OS/build versions in release evidence rather than assuming parity.

## 3. Canonical test datasets

### Dataset A — First run

- Zero ideas
- No settings beyond defaults
- No recovery drafts

### Dataset B — Everyday board

- 24 ideas across all lifecycle stages
- 6 root projects
- 2–5 branches per selected project
- Mix of Active, Paused, Dormant, Completed, Candidate, and Rejected
- 100 meaningful events
- Mix of URL, managed-file, missing external-file, and unsupported-preview references

### Dataset C — Deep lineage

- One root
- Depth 8
- 80 nodes
- Uneven sibling groups
- Multiple Active branches
- Rejected and Paused branches at different depths
- 20 combine cross-links

### Dataset D — Scale

- 1,000 ideas
- 120 project roots
- 10,000 meaningful events
- 2,000 references
- One project with 250 nodes and 300 relations
- Long titles, summaries, and continuity text

### Dataset E — Migration fixtures

- One database for every released schema version
- Current-version database
- Partially migrated/failed transaction fixture
- Corrupt database copy
- Database with unknown future enum/version for graceful handling test

### Dataset F — Accessibility edge cases

- Duplicate titles in separate branch paths
- Titles containing emoji, RTL text, CJK, accented Latin, and long unbroken strings
- Every state represented without relying on project accents
- Text scaling and high contrast enabled

## 4. Feature acceptance criteria

### 4.1 First-run board

- [ ] App displays the Stage Board structure even with no ideas.
- [ ] Empty state explains the purpose in one concise message.
- [ ] New Idea is keyboard reachable and visually primary.
- [ ] `Ctrl+N` opens Quick Capture.
- [ ] No placeholder metrics or fabricated activity are shown.
- [ ] Screen reader announces empty state and capture action.

### 4.2 Quick Capture

- [ ] Title receives focus on open.
- [ ] Empty/whitespace title cannot submit.
- [ ] Duplicate titles are allowed.
- [ ] Valid capture creates a root idea in Captured and a Capture event atomically.
- [ ] Double-click/double-submit cannot create duplicates.
- [ ] Failure preserves entered title/note.
- [ ] Retry can commit the same draft once.
- [ ] Successful capture becomes visible without full application reload.
- [ ] Focus moves to the new idea workspace.
- [ ] Screen reader announces success/failure.
- [ ] Escape closes the topmost capture surface predictably.

### 4.3 Stage Board

- [ ] Every lifecycle stage has a stable lane.
- [ ] Empty lanes remain visible.
- [ ] Ideas appear in exactly one lifecycle lane.
- [ ] Paused and Completed remain interactive.
- [ ] Dormant does not change lane.
- [ ] Card title, summary, and continuity cue remain legible at supported scaling.
- [ ] Card selection and keyboard focus are visually distinct.
- [ ] Board handles 1,000 ideas without creating an unbounded visual tree.
- [ ] Horizontal navigation and scroll retain stage orientation.
- [ ] Board restores prior scroll/selection safely after view switching.

### 4.4 Attention filters

- [ ] Active, Paused, Dormant, and Completed filters are inclusive.
- [ ] Reset returns to all normal states.
- [ ] Filtering never mutates idea state.
- [ ] Filtered empty differs from first-run empty.
- [ ] Filter summary is visible in compact layout.
- [ ] Result count change is announced.
- [ ] Focus workspace remains open when its card becomes hidden and indicates the condition.

### 4.5 Open and close Focus

- [ ] Every card, node, event, and search result can open the correct idea.
- [ ] Focus shows title, stage, lineage context, latest work, last decision, and next step.
- [ ] Wide layout uses side overlay; compact uses full-surface behavior.
- [ ] Closing restores focus to invoker or documented fallback.
- [ ] Escape cancels active field edit before closing workspace.
- [ ] A missing/deleted idea produces a recoverable Not Found state.
- [ ] Underlying card/node remains selected while Focus is open.

### 4.6 Continuity editing and autosave

- [ ] Local draft updates immediately.
- [ ] Save occurs after debounce, on blur, on `Ctrl+S`, and before dependent commands.
- [ ] UI never claims Saved before commit.
- [ ] Save failure preserves draft and exposes Retry.
- [ ] Closing after failure stores a recovery draft when possible.
- [ ] Revision conflict cannot silently overwrite newer content.
- [ ] Conflict UI provides Reload, Keep Draft, and Review paths.
- [ ] Autosave does not create a history event per edit.
- [ ] Escape restores field's last committed value while editing.
- [ ] Text controls retain native text undo behavior.

### 4.7 Resume experience

- [ ] A returning user can identify what the idea is and its intended outcome without opening history.
- [ ] Last Worked On, Last Decision, and Next Step are visible together.
- [ ] Empty continuity fields use inviting, non-judgmental prompts.
- [ ] Opening a Dormant idea does not clear dormancy.
- [ ] Recording meaningful progress clears derived dormancy.
- [ ] Resume from Paused offers the prior active stage as default.
- [ ] Resume action does not create an event merely by opening.

### 4.8 Lifecycle transitions

- [ ] Every allowed matrix transition succeeds through one policy.
- [ ] No-op transition does not create duplicate history.
- [ ] Stage picker, drag, keyboard move, menu, and command palette produce equivalent state/event results.
- [ ] Pausing retains previous active stage.
- [ ] Resuming uses or allows changing suggested stage.
- [ ] Completing records optional outcome without requiring unnecessary fields.
- [ ] Reopening preserves the original Completion event.
- [ ] Failed commit returns UI to source state and offers Retry.
- [ ] Successful transition is announced with old/new stages.

### 4.9 Drag-and-drop

- [ ] Simple click does not accidentally start drag.
- [ ] Drag preview appears after threshold.
- [ ] Source placeholder remains.
- [ ] Valid targets are distinct from invalid targets without color alone.
- [ ] Edge auto-scroll is bounded and cancellable.
- [ ] Escape cancels and restores source.
- [ ] Drop executes one domain command.
- [ ] Persistence failure visibly reverts placement.
- [ ] Reduced-motion mode removes spatial travel while preserving result.
- [ ] Equivalent keyboard operation is discoverable.

### 4.10 Record progress

- [ ] Required progress text is validated.
- [ ] Commit creates one Progress event.
- [ ] Last Worked On updates coherently.
- [ ] Optional Next Step updates in same operation.
- [ ] Meaningful activity timestamp updates.
- [ ] Undo reverses event and coupled fields when eligible.
- [ ] Failure leaves composer content intact.

### 4.11 Record decision

- [ ] Required decision is validated.
- [ ] Rationale and alternatives remain optional.
- [ ] Commit creates one Decision event.
- [ ] Last Decision updates.
- [ ] Optional outcome update shares operation ID.
- [ ] Undo and failure behavior are coherent.

### 4.12 Branch creation

- [ ] Branch can be created from root or branch at any depth.
- [ ] Source remains unchanged unless explicit copy options affect references only.
- [ ] New branch gets unique identity and exactly one parent.
- [ ] Default stage and direction match product policy.
- [ ] Selected continuity/reference inheritance creates independent records or safe shared attachment references.
- [ ] Source and branch events share operation ID.
- [ ] Project-family queries include new branch immediately.
- [ ] Map visualizes the new relation.
- [ ] Timeline includes the branch event under the root project.
- [ ] Cycle creation is impossible.
- [ ] Undo is available only before dependent work makes deletion unsafe.

### 4.13 Direction state

- [ ] Candidate, Active, and Rejected transitions follow matrix.
- [ ] Rejected remains visible, searchable, and openable.
- [ ] Reconsidering preserves rejection history.
- [ ] Direction change does not silently change lifecycle stage.
- [ ] Map and lineage list update consistently.
- [ ] State is communicated through label and line/shape, not only color.

### 4.14 Combine

- [ ] Source cannot combine into itself.
- [ ] Duplicate active relation is rejected.
- [ ] Destination selector is project-aware.
- [ ] Both source and destination remain after commit.
- [ ] Combine relation does not alter ancestry/root.
- [ ] Source/destination events share operation ID.
- [ ] Optional pause/reject choices are explicit and atomic.
- [ ] Map cross-link is visually distinct from Branch.
- [ ] Timeline explains source and destination.
- [ ] Undo removes relation and coupled optional changes when safe.

### 4.15 Project selector

- [ ] `All projects` is available.
- [ ] Root list shows unique project identity and branch count.
- [ ] Selecting project in Map updates Timeline selection.
- [ ] Selecting project in Timeline updates Map selection.
- [ ] Selected root plus every descendant is included.
- [ ] Rejected, Paused, Dormant, and Completed descendants remain present unless view-specific filters explicitly hide them.
- [ ] Missing/deleted selected root falls back safely.
- [ ] Board is not silently filtered by this selector.

### 4.16 Idea Map

- [ ] All-project and single-project states render.
- [ ] Root-only project has meaningful empty-branch state.
- [ ] Branch ancestry is clear at every depth.
- [ ] Active, Candidate, Rejected, and CombinedInto treatments are distinct without color alone.
- [ ] Selected node and keyboard-focused node are distinct.
- [ ] Node click/Enter opens correct idea.
- [ ] Keyboard can reach parent, siblings, children, and root.
- [ ] Fit, zoom, center selected, and pan stay within defined bounds.
- [ ] Project change cancels/ignores stale layout results.
- [ ] New branch preserves context around source.
- [ ] Combine does not trigger unnecessary tree reparenting.
- [ ] Layout failure falls back to full lineage list.
- [ ] Every map action exists in lineage list.
- [ ] 250-node scale project remains usable within agreed performance budget.

### 4.17 Timeline

- [ ] Events order deterministically by timestamp and sequence.
- [ ] Relative dates include accessible absolute timestamps.
- [ ] Project selection scopes root and all descendants.
- [ ] Event-type filters are inclusive and reversible.
- [ ] Event activation opens idea and highlights corresponding history event.
- [ ] Related source/destination links are accessible for branch/combine events.
- [ ] Load Earlier preserves scroll anchor.
- [ ] New event does not yank a user who is reading older history.
- [ ] Timeline handles 10,000 events through paging/virtualization.
- [ ] Empty, filtered empty, initial loading, load-more failure, and query failure states are distinct.

### 4.18 References

- [ ] URL syntax validation is clear.
- [ ] Non-HTTP scheme requires confirmation.
- [ ] Managed file is not committed before copy succeeds.
- [ ] External link never grants app deletion ownership.
- [ ] Missing external file retains metadata and offers Relocate.
- [ ] Failed open does not delete reference.
- [ ] Managed removal distinguishes unlink from file deletion.
- [ ] Filename sanitization prevents traversal.
- [ ] Large attachment copy reports progress and cancellation.
- [ ] Reference states are screen-reader legible.

### 4.19 Search and command palette

- [ ] `Ctrl+K` opens and focuses query.
- [ ] Empty query shows useful recent items/commands.
- [ ] Search finds title, continuity, event, and reference-name matches as scoped.
- [ ] Duplicate titles are disambiguated by branch path/project.
- [ ] Stale query results are cancelled/ignored.
- [ ] Arrow/Enter/Escape behavior is conventional.
- [ ] Commands invoke the same handlers and policy as visible actions.
- [ ] Focus returns to invoker after close.

### 4.20 Undo and recovery

- [ ] `Ctrl+Z` respects native text undo while editing.
- [ ] Application undo works outside text editing.
- [ ] Toast remains keyboard reachable and pauses timeout on focus.
- [ ] Ineligible stale operation cannot corrupt current state.
- [ ] Recovery Center shows drafts and failed operations.
- [ ] Restoring a draft never silently overwrites a newer revision.
- [ ] Backup and restore validate manifests and schema.
- [ ] Restore failure leaves active database untouched.

## 5. Domain unit tests

Use parameterized tests for the complete lifecycle matrix:

```text
Given source stage
And target stage
When transition policy evaluates
Then result matches matrix
And required payload/event kind is produced
```

Additional domain suites:

- Attention derivation immediately before, at, and after threshold
- Explicit clock/timezone independence
- Deep root resolution
- Branch-cycle detection: self, ancestor, descendant, multi-hop
- Exactly-one-parent invariant
- Combine validation
- Root and branch default direction
- Direction transition matrix
- Event-generation matrix
- Archive-family policy
- Reference ownership rules
- Revision increment and conflict
- Undo eligibility/invalidation
- Stable event ordering

Use deterministic fake clock and ID generator.

## 6. Application/use-case tests

Each command test should verify:

- Preconditions
- Repository calls/transaction
- Current-state changes
- Event(s) and operation ID
- Meaningful-activity timestamp
- Undo entry
- Change notification
- Error mapping

Required use-case suites:

- Capture
- Edit continuity
- Record progress
- Record decision
- Change stage
- Pause/resume
- Complete/reopen
- Branch
- Change direction
- Combine/remove combine
- Add/remove/relocate reference
- Archive/restore
- Backup/restore orchestration

Inject repository failure at every intermediate operation and assert no partial commit.

## 7. SQLite and migration tests

### Repository integration

- CRUD for every durable record
- Transaction rollback
- Foreign-key enforcement
- Unique relation constraints
- Project-family recursive query
- Event paging and ordering
- Board grouping/filter query
- Full-text/search query escaping
- Revision update with expected revision
- Concurrent operation simulation
- Managed attachment metadata consistency

### Migration

For every prior schema fixture:

1. Copy fixture to isolated temp directory.
2. Open through production migration runner.
3. Assert current schema version.
4. Assert all records and relationships preserved.
5. Assert attention and project projections remain equivalent.
6. Reopen to prove migration idempotency.
7. Run integrity check.

Failure tests:

- Migration interrupted before commit
- Insufficient disk
- Read-only file
- Locked database
- Corrupt database
- Unknown newer schema

## 8. Presentation/MVUX tests

Test feature models without visual automation:

### Shell

- Primary view switching
- Shared Map/Timeline project selection
- View-specific state retention
- Overlay priority and Escape behavior
- Focus restoration target

### Board

- Lane projection
- Attention filter result
- Filtered empty
- Move command state: idle → committing → success/failure
- Selection when card disappears due to filter

### Focus

- Loading/loaded/not-found/error
- Draft dirty/save/saved/failure/conflict
- Section selection
- Event highlight from Timeline invocation
- Close with pending/failed draft

### Map

- Stale query cancellation
- Selected project lineage
- Root-only state
- Layout failure fallback
- Selection persistence through relayout
- Viewport restoration

### Timeline

- Project scoping
- Filtered paging
- New-events-available behavior
- Load-earlier failure preserving current rows

## 9. Component and visual testing

Use the Design Gallery and screenshot comparison where stable across the target environment.

Required snapshots/states:

- Idea Card: rest, hover, keyboard focus, selected, dragging, Active, Paused, Dormant, Completed, Candidate, Rejected
- Lane: empty, populated, valid/invalid drop
- Focus: loaded, empty continuity, editing, saving, failed, conflict, read-only
- Map node: root, active branch, candidate, rejected, selected+focused combinations
- Edge legend: branch, candidate, rejected, combine
- Timeline event types
- Capture/Branch/Combine dialogs: ready, validation, submitting, failure
- Reference: available, missing, copy failed, unsupported
- Global error/recovery states

Run in:

- Light
- Dark
- High contrast where screenshot tooling is meaningful
- 100% and 200% text scaling
- Reduced motion on/off for resting-state equivalence

Do not use pixel diffs as the only validation for text rendering across operating systems.

## 10. Keyboard-only test script

A release candidate must pass this manual script without mouse:

1. Launch app.
2. Move among top-bar controls with Tab/Shift+Tab and F6.
3. Open Quick Capture with `Ctrl+N`.
4. Capture a named idea.
5. Edit summary and all resume fields.
6. Save with `Ctrl+S`.
7. Close Focus and verify focus returns to card.
8. Move card to Exploring through menu/keyboard.
9. Open card and record progress.
10. Branch it.
11. Mark branch Active.
12. Open Map with `Ctrl+2`.
13. Select project.
14. Navigate root/child/siblings and open branch.
15. Return to map and use Fit/Zoom.
16. Open Timeline with `Ctrl+3`; confirm project selection remains.
17. Filter events and open branch event.
18. Add a URL reference.
19. Open command palette and execute Show in Map.
20. Undo the last eligible operation.
21. Trigger and recover from a simulated save failure.
22. Open Settings and return.
23. Exit and relaunch; verify restoration.

Record every point where focus is lost, invisible, or unexpectedly jumps.

## 11. Screen-reader test script

Test with a primary screen reader on the main release platform and spot-check others where supported.

Verify:

- Product and primary view names
- View switcher selection semantics
- Stage lane group name and count
- Card full accessible value and position
- Filter checked/multi-selected states
- Focus workspace heading and field labels
- Save announcements
- Stage-move announcement
- Branch relationship announcement
- Map node parent/child/direction information
- Non-spatial lineage list equivalence
- Timeline date/event semantics
- Dialog names, descriptions, errors, and default action
- Toast focus and Undo action
- Recovery/error severity

No unlabeled `Button`, `Custom`, or ambiguous repeated “More” should remain without contextual accessible names.

## 12. Accessibility visual checks

- Focus indicator meets contrast and is never clipped.
- Selected state is distinct from focus.
- State labels remain available when accent colors are removed/grayscaled.
- Text and controls reflow at 200% scaling.
- Minimum target sizes remain usable.
- No essential action appears only on hover.
- Dashed/solid edges have labels/glyph equivalents.
- High contrast preserves node and lane boundaries.
- Disabled styling is used only for genuinely unavailable controls, not for Paused/Completed/Rejected items.
- Error and warning states include icon/text.

## 13. Performance plan

### Measurements

Capture:

- Cold startup to interactive shell
- Warm startup
- First board projection
- View switch Board → Map → Timeline
- Quick capture commit-to-visible
- Focus open
- Autosave commit
- Stage move commit
- Single-project graph query
- Graph layout
- Map render and interaction frame stability
- Timeline first page and Load Earlier
- Search first result
- Memory at Everyday and Scale datasets

### Initial budgets

Set final budgets on agreed baseline hardware. Initial guardrails:

- Avoid blocking the UI thread on database I/O, graph layout, attachment copy, or backup.
- Board scroll should feel continuous with the Scale dataset.
- Pointer drag must remain responsive while board query updates occur.
- Map interaction should remain responsive at 250 nodes/300 relations.
- Timeline should not instantiate all 10,000 event visuals.
- Startup should not load full reference previews or full history.

### Regression process

- Store benchmark baselines per release.
- Fail CI only after stable benchmarking infrastructure exists; until then, alert on significant regressions.
- Profile visual tree count, allocations, database query plans, and UI-thread work.
- Include cancellation tests for repeated fast project switching.

## 14. Resilience test plan

Inject or simulate:

- Database locked for short and extended periods
- Disk full during text save
- Disk full during managed attachment copy
- App crash during autosave
- App crash after file copy but before reference commit
- App crash during branch transaction
- Read-only data directory
- Database corruption
- Backup corruption
- Restore interrupted
- Missing external file
- Permission-denied file
- Invalid/unsupported URL scheme
- Map layout exception
- Out-of-order async query completion
- System timezone change
- Clock moving backward/forward
- Window restored to disconnected display

For each scenario assert:

- No silent data loss
- Current committed state remains coherent
- Draft/operation recovery path exists
- Message says what failed and what was preserved
- User can continue browsing when safe
- Logs exclude private idea content

## 15. Security and privacy tests

- Path traversal attempts in imported filename
- Backup manifest referencing outside extraction directory
- Malformed database/import data
- HTML export escaping, if export exists
- Non-HTTP URI confirmation
- External file is never deleted by reference removal
- Managed attachment deletion scope
- Diagnostics export contains IDs/errors but no idea body/path/URL by default
- Temporary files are cleaned or protected appropriately
- Symlink behavior is evaluated on macOS/Linux when managing files

## 16. Internationalization and text tests

Even if the first release ships in one language:

- No concatenated sentence fragments for event titles.
- Dates/times use locale formatting.
- Long localized strings can expand.
- RTL content inside idea fields remains readable.
- Unicode normalization does not corrupt search or IDs.
- Case-insensitive search behavior is documented.
- CJK and emoji titles render in cards and map nodes.
- Relative date labels do not rely on English string parsing.

## 17. Packaging and upgrade acceptance

For each release target:

- [ ] Clean install launches.
- [ ] Data directory is created with correct permissions.
- [ ] App can create/open database.
- [ ] File picker and URL launcher work.
- [ ] Upgrade from previous release preserves all data.
- [ ] Migration backup is created when required.
- [ ] Window/theme/session settings survive upgrade.
- [ ] Uninstall behavior matches documented data-retention policy.
- [ ] Reinstall can reopen retained data when intended.
- [ ] Package version appears in diagnostics.
- [ ] Signed/notarized artifact passes OS checks where required.

## 18. Release blockers

Do not release with any of these known issues:

- Data loss or partial branch/combine transaction
- Silent autosave failure
- Revision conflict silently overwriting content
- Branch cycle or incorrect project-family query
- Map/Timeline project selector disagreement
- Core operation unavailable without pointer
- Focus lost behind an overlay or unrecoverable keyboard trap
- Critical control unlabeled to screen reader
- High-contrast state unreadable
- Migration failure without recovery path
- Managed attachment deletion affecting an external file
- Corrupt restore replacing a valid active database
- Scale dataset causing sustained UI freeze or unbounded memory growth
- Logs exposing user idea text or file paths by default

## 19. Release evidence checklist

Archive with each release:

- Build and package identifiers
- Test summary by layer
- Migration fixture results
- Keyboard script recording/checklist
- Screen-reader checklist
- Light/dark/high-contrast screenshots
- Reduced-motion verification
- Performance measurements and baseline comparison
- Clean-install and upgrade results
- Known limitations
- Updated ADRs and schema documentation
- Backup/restore validation

## 20. Post-release validation

When diagnostics are user-enabled and privacy-approved, monitor locally aggregated categories such as:

- Command failure type
- Migration failure type
- Recovery draft creation/restoration
- Map layout failure
- Attachment copy/open failure
- Slow operation category

Do not collect idea content. Product feedback should focus on whether users can resume, branch, and understand history—not vanity engagement metrics.
