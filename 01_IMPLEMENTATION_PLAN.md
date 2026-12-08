# Implementation Plan

## 1. Objective

Rebuild the current Idea Board prototype as a robust Uno Platform desktop application that preserves the product's defining qualities:

- Ideas can be captured before they are fully formed.
- The board makes lifecycle position legible without becoming a generic Kanban system.
- Each idea preserves enough continuity to resume after a long absence.
- Branches remain visually and historically connected to their origin.
- The map and timeline can show all projects or isolate one project's entire lineage.
- The application remains calm, spacious, keyboard-capable, accessible, and local-first.

The goal is not pixel-for-pixel translation of the HTML. The goal is a native desktop interpretation with equivalent or better behavior, state integrity, and interaction quality.

## 2. First-release scope

### Included

- Local idea creation and editing
- Seven lifecycle stages
- Stage Board with pointer and keyboard movement
- Active, Paused, Dormant, and Completed attention filters
- Project selector in Idea Map and Timeline
- Project lineage map with branches and combine relationships
- Project timeline of meaningful events
- Focus workspace with summary, latest work, last decision, next step, history, branches, and references
- Branch creation and branch state management
- Non-destructive branch combining
- Link and local-file references
- Local SQLite persistence
- Autosave, save-state feedback, undo, and crash-safe recovery
- Search and command palette
- Keyboard shortcuts and screen-reader semantics
- Light, dark, and high-contrast-compatible resources
- Desktop publishing for supported Skia Desktop platforms

### Explicitly deferred

- Accounts and authentication
- Cloud synchronization
- Real-time collaboration
- Shared team workspaces
- Comments, mentions, and assignments
- Calendar scheduling
- Estimation, velocity, productivity scores, or gamification
- Rich document editing comparable to a full notes application
- Arbitrary infinite-canvas placement
- Mobile-first UI
- Plugin architecture
- Public API

Deferred features must not distort the first-release domain model. Stable IDs, timestamps, revision tokens, and explicit relationships should leave a safe path to future synchronization.

## 3. Delivery principles

1. **Build domain rules before visual polish.** The same transition must behave identically whether triggered by drag, keyboard, stage picker, command palette, or future API.
2. **Keep one source of truth.** Board, Map, Timeline, Focus, and search read the same repository-backed domain state.
3. **Separate durable from transient state.** Selection and drag previews are UI state; stage changes and decisions are domain state.
4. **Record intent, not noise.** A meaningful event explains a change. It is not a raw audit of every keystroke.
5. **Design keyboard behavior with pointer behavior.** Keyboard support is not a retrofit.
6. **Make failure visible and recoverable.** No optimistic operation may silently disappear after a persistence failure.
7. **Add motion only after state transitions are correct.** Animations communicate causality; they never substitute for it.
8. **Continuously test with realistic scale.** A beautiful board with ten cards is not sufficient evidence of production readiness.

## 4. Workstreams

### A. Product and domain

- Finalize lifecycle, direction, attention, project, event, and relationship rules.
- Approve copy vocabulary and remove project-management jargon.
- Define what creates a meaningful event.
- Define deletion, archive, rejection, branch, and combine semantics.

### B. Platform foundation

- Create the Uno solution and desktop target.
- Configure Uno.Sdk features, hosting, dependency injection, logging, serialization, storage, and navigation.
- Establish theme resources, typography, spacing, and shared controls.
- Add SQLite repository, migrations, backups, and seed data.

### C. Feature UI

- App shell and board
- Focus workspace
- Capture and editing
- Branching and combine flows
- Project map
- Project timeline
- Search, commands, settings, and recovery

### D. Quality

- Domain unit tests
- Repository and migration tests
- View-model/model tests
- Accessibility testing
- Keyboard-only testing
- Visual regression checks
- Performance and resilience testing
- Packaging and clean-install validation

## 5. Milestones

Milestones are ordered by dependency. Each one should produce a runnable, reviewable application slice.

### Milestone 0 — Specification lock and application skeleton

**Build**

- Confirm the domain vocabulary in `00_README.md`.
- Record architecture decisions for MVUX, SQLite, lineage-derived projects, and current-state-plus-event-log persistence.
- Create solution structure and CI.
- Add app host, DI, logging, navigation, theme resources, and an empty shell.
- Add a development-only Design Gallery page for tokens and controls.

**Exit criteria**

- The application launches on every supported development desktop target.
- Light, dark, and high-contrast resource switching can be exercised.
- CI restores, builds, tests, and packages a smoke artifact.
- No feature code directly instantiates repositories or system services.

### Milestone 1 — Domain kernel and durable storage

**Build**

- Implement immutable IDs, entities, value objects, enums, and transition policies.
- Implement project-family traversal and cycle prevention.
- Implement attention-state derivation.
- Implement meaningful-event creation rules.
- Implement SQLite schema, indexes, migrations, transactions, and repository queries.
- Implement attachment storage abstraction and orphan cleanup.
- Add sample-data seeding only for development/demo builds.

**Exit criteria**

- Unit tests cover every permitted and rejected lifecycle transition.
- Branch and combine operations are atomic.
- Reloading from SQLite reproduces the same project families, order, and history.
- Failed writes do not leave partial relations or partial events.
- Migration tests open every prior test schema and produce the expected current schema.

### Milestone 2 — Board, capture, and focus continuity

**Build**

- App shell with Board, Map, and Timeline view switcher.
- Stage Board lanes and virtualized card collections.
- Quick Capture dialog and global shortcut.
- Idea card open/selection behavior.
- Focus workspace with continuity fields and meaningful history.
- Stage picker and keyboard move commands.
- Attention filters and search integration.
- Autosave state, retry, recovery draft, and undo.

**Exit criteria**

- A user can capture, open, edit, move, close, restart, and resume an idea without losing context.
- Board filters do not mutate underlying data.
- Every state-changing operation has keyboard parity.
- Save failures remain visible and retryable.
- Focus returns to the invoking card when the workspace closes.

### Milestone 3 — Branching and lineage

**Build**

- Branch composer with inherited context preview.
- Candidate, Active, and Rejected branch direction states.
- Parent, child, and project-root navigation.
- Combine-branches dialog and relationship model.
- Lineage summary in the focus workspace.
- Branch-aware project selector shared between Map and Timeline.

**Exit criteria**

- A branch receives its own identity, notes, state, references, and history.
- The original idea is never overwritten by branching.
- Project-family queries include descendants at any depth.
- Cycles and duplicate active combine relations are rejected with usable feedback.
- Rejected branches remain inspectable unless explicitly deleted.

### Milestone 4 — Project Map and Timeline

**Build**

- Deterministic rooted-tree layout service.
- XAML map nodes and Skia edge layer.
- Pan, zoom, fit, selection, and keyboard traversal.
- All-project and single-project map modes.
- Chronological timeline with project filter, event-type filter, and date grouping.
- View-state preservation when switching among Board, Map, and Timeline.

**Exit criteria**

- Selecting a project in either Map or Timeline synchronizes the other view.
- A single-project view includes the root and all descendants.
- Combine relationships are visually distinct from branch ancestry.
- Project map remains legible with deep branches and rejected/paused directions.
- Timeline ordering is deterministic and paged for large histories.
- Reduced-motion mode preserves every state cue without spatial animation.

### Milestone 5 — References, command system, resilience, and release

**Build**

- URL and local-file references with missing-file handling.
- Search and command palette.
- Settings, backup, restore, export, and recovery surfaces.
- Window/session restoration.
- Accessibility and contrast fixes.
- Performance tuning and startup optimization.
- Packaging, installer/update strategy, diagnostics, and release documentation.

**Exit criteria**

- A clean install, upgrade, backup, restore, and uninstall are validated.
- The app handles read-only storage, full disk, corrupted attachment, and interrupted write scenarios without silent loss.
- Accessibility and keyboard scripts pass.
- Performance budgets pass against the scale dataset.
- All release-blocking criteria in `06_ACCEPTANCE_AND_TEST_PLAN.md` pass.

## 6. Recommended backlog epics

1. Application foundation
2. Domain and transition policy
3. Persistence and migrations
4. Theme and component primitives
5. Board and filters
6. Quick capture
7. Focus continuity workspace
8. Editing and autosave
9. Branching and direction management
10. Combine relationships
11. Project map
12. Project timeline
13. References and attachments
14. Search and command palette
15. Undo, recovery, backup, and restore
16. Accessibility and keyboard support
17. Performance and large-data behavior
18. Packaging, diagnostics, and release

Every story that mutates domain state should identify:

- The command
- Preconditions
- Atomic persistence boundary
- Meaningful event, if any
- Undo inverse
- Success feedback
- Failure and recovery behavior
- Accessibility announcement
- Analytics/diagnostic event, if collected locally and transparently

## 7. Implementation sequencing inside a feature

Use this sequence for each vertical slice:

1. Write or update domain policy tests.
2. Implement the command/use case.
3. Add repository transaction and query support.
4. Expose immutable feature state through MVUX.
5. Add semantic XAML structure and keyboard path.
6. Apply visual states and motion.
7. Add accessibility names, roles, positions, and announcements.
8. Add resilience and retry paths.
9. Validate with realistic data and reduced motion.
10. Update briefs or ADRs when behavior changes.

## 8. Data migration policy

- Give every schema migration a monotonically increasing version.
- Migrations must be transactional where SQLite permits.
- Never rewrite meaningful history to match a new presentation model.
- Store timestamps in UTC and display them in local time.
- Preserve unknown future-compatible enum values where practical; otherwise fail loudly with recovery guidance.
- Before a destructive migration, create a versioned backup.
- Keep fixture databases for each released schema in automated tests.
- Application startup must distinguish migration, corruption, lock, and permission failures.

## 9. Quality gates per pull request

A feature pull request is not complete unless applicable gates pass:

- Build and analyzer warnings are clean.
- Unit and integration tests pass.
- New domain behavior has positive and negative tests.
- Keyboard interaction has been exercised.
- Focus order and focus return are correct.
- Light, dark, high contrast, and 200% text scaling have been checked.
- Reduced-motion behavior has been checked.
- Empty, loading, saving, failure, and recovery states exist.
- Large-data behavior has been considered.
- UI copy uses the approved product vocabulary.
- Screenshots or a short recording show the complete state transition, not only the resting state.

## 10. Primary risks and mitigations

### Risk: the app becomes a Kanban clone

**Mitigation:** keep lane controls quiet, make continuity and lineage first-class, avoid counts as performance metrics, and review every new feature against the thinking-environment principle.

### Risk: lifecycle and status contradict each other

**Mitigation:** persist one lifecycle stage, one direction state, and only explicit overrides. Derive attention state through a single policy service.

### Risk: history becomes noisy

**Mitigation:** generate events only through named use cases. Text autosave updates state without creating an event until the user records progress, makes a decision, changes stage, branches, combines, pauses, resumes, or completes.

### Risk: graph rendering becomes fragile

**Mitigation:** separate graph query, deterministic layout, edge rendering, and node interaction. Use Skia only for connections; retain XAML controls for accessible nodes.

### Risk: drag-and-drop becomes the only efficient path

**Mitigation:** expose identical move commands through stage picker, context menu, command palette, and keyboard shortcuts.

### Risk: local files break when moved

**Mitigation:** distinguish managed attachments copied into app storage from external file links. Show missing state, preserve metadata, and offer Relocate, Remove Link, or Keep Missing.

### Risk: persistence failures are hidden by optimistic UI

**Mitigation:** use operation IDs, visible save state, rollback or retained retry state, recovery drafts, and structured logs.

### Risk: future sync is blocked by local design

**Mitigation:** use stable IDs, UTC timestamps, revision tokens, append-only meaningful events, deterministic commands, and repository boundaries without prematurely building distributed conflict resolution.

## 11. Definition of done for the first release

The release is done when a user can:

1. Capture an incomplete thought in a few seconds.
2. Find it on the board later.
3. Understand its current stage and attention state.
4. Open it and immediately see the last work, last decision, and next step.
5. Record progress and decisions without creating a noisy audit trail.
6. Branch it into multiple directions without losing the source.
7. mark a branch Active, Candidate, or Rejected.
8. Combine insight from one branch into another while preserving both histories.
9. Filter Map and Timeline to one project family.
10. Navigate and perform core operations with keyboard and assistive technology.
11. Close and reopen the app without losing data, selection context, or unfinished recoverable edits.
12. Recover meaningfully from expected storage and reference failures.

The release is not done if the happy path works but continuity, failure, keyboard, or historical integrity is incomplete.
