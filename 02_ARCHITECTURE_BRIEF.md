# Uno Platform Architecture Brief

## 1. Architectural intent

The application should be a local-first desktop system whose architecture makes idea history, branching, continuity, and recovery trustworthy. Visual complexity must not leak into the domain model, and visual state must not become the source of truth.

The recommended shape is:

```text
Uno XAML desktop shell
        ↓
MVUX feature models and immutable UI state
        ↓
Application commands and query services
        ↓
Domain policies and value objects
        ↓
Repository / SQLite / attachment storage
```

Cross-cutting concerns—logging, clock, ID generation, undo, backups, import/export, and diagnostics—enter through interfaces and dependency injection.

## 2. Platform baseline

### Recommended target

- Uno Platform 6.6 or later
- .NET 10
- Skia Desktop common target: `net10.0-desktop`
- Windows, macOS, and Linux from one desktop head where supported by Uno
- XAML as the primary UI technology
- Compiled bindings with `x:Bind` where practical

### Recommended Uno.Sdk features

Use only features the application needs, but the likely set is:

- `Skia`
- `SkiaRenderer`
- `Material`
- `Toolkit`
- `Mvux`
- `Hosting`
- `Navigation`
- `Serialization`
- `Storage`
- `ThemeService`

Confirm exact feature names and versions against the current Uno.Sdk documentation when creating the project.

### Why MVUX

MVUX is the preferred application-state model because the product benefits from:

- Immutable snapshots
- Explicit inputs and state changes
- Predictable unidirectional flow
- Easier command testing
- Safer coordination among Board, Map, Timeline, and Focus
- Less accidental coupling between transient UI state and durable domain state

Use conventional mutable view models only for tightly local visual mechanics that do not represent application truth—for example a map viewport controller or a drag adorner. Even then, keep them behind a small interface owned by the view.

## 3. Solution structure

```text
IdeaBoard.sln
└─ src/
   ├─ IdeaBoard.App/                 Uno application, XAML, resources, shell
   ├─ IdeaBoard.Presentation/        MVUX models, feature state, formatters
   ├─ IdeaBoard.Application/         Commands, queries, use cases, ports
   ├─ IdeaBoard.Domain/              Entities, value objects, policies
   ├─ IdeaBoard.Infrastructure/      SQLite, file storage, backups, OS adapters
   └─ IdeaBoard.DesignData/          Demo fixtures and Design Gallery data
└─ tests/
   ├─ IdeaBoard.Domain.Tests/
   ├─ IdeaBoard.Application.Tests/
   ├─ IdeaBoard.Infrastructure.Tests/
   ├─ IdeaBoard.Presentation.Tests/
   └─ IdeaBoard.UiTests/
└─ docs/
   ├─ adr/
   ├─ design/
   └─ migrations/
```

A smaller team may combine `Presentation` into `App` and `Infrastructure` into one project initially, but domain and application logic should remain independently testable.

### Dependency direction

```text
App → Presentation → Application → Domain
App → Infrastructure → Application → Domain
```

- `Domain` references no UI, storage, or Uno packages.
- `Application` references `Domain` and defines ports/interfaces.
- `Infrastructure` implements application ports.
- `Presentation` turns use cases and query streams into screen state.
- `App` owns XAML, resources, platform host, and composition root.

## 4. Domain model

### 4.1 Project identity

A project is derived from lineage:

- An `IdeaNode` with no branch parent is a root.
- The root plus all descendants connected by `Branch` relations form a project family.
- A project selector stores the root idea ID, not a separate mutable project membership list.

This prevents membership drift and makes nested branches predictable.

### 4.2 Core records

Illustrative C# shape:

```csharp
public sealed record IdeaNode(
    IdeaId Id,
    string Title,
    string Summary,
    IdeaStage Stage,
    DirectionState Direction,
    AttentionOverride? AttentionOverride,
    string IntendedOutcome,
    string LastWorkedOn,
    string LastDecision,
    string NextStep,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset LastMeaningfulActivityAt,
    long Revision,
    bool IsArchived);

public sealed record IdeaRelation(
    RelationId Id,
    IdeaId FromIdeaId,
    IdeaId ToIdeaId,
    RelationKind Kind,
    DateTimeOffset CreatedAt,
    string? Rationale);

public sealed record IdeaEvent(
    EventId Id,
    IdeaId IdeaId,
    ProjectRootId ProjectRootId,
    IdeaEventKind Kind,
    DateTimeOffset OccurredAt,
    string Title,
    string? Detail,
    EventPayload Payload,
    OperationId OperationId);

public sealed record IdeaReference(
    ReferenceId Id,
    IdeaId IdeaId,
    ReferenceKind Kind,
    string DisplayName,
    Uri? Url,
    string? ManagedRelativePath,
    string? ExternalPath,
    string? MediaType,
    DateTimeOffset AddedAt,
    ReferenceAvailability Availability);
```

The concrete implementation may split long text fields into an `IdeaContinuity` value object.

### 4.3 Lifecycle stage

```csharp
public enum IdeaStage
{
    Captured,
    Exploring,
    Shaping,
    Prototyping,
    Building,
    Paused,
    Completed
}
```

Do not persist a second generic `Status` value that can contradict `Stage`.

### 4.4 Direction state

```csharp
public enum DirectionState
{
    Candidate,
    Active,
    Rejected
}
```

- Root ideas default to `Active`.
- New branches default to `Candidate` unless the user explicitly makes them active.
- A project may contain multiple active branches when the user is intentionally pursuing parallel directions.
- Rejection is reversible and does not delete the branch.

### 4.5 Attention state

```csharp
public enum AttentionState
{
    Active,
    Paused,
    Dormant,
    Completed
}
```

Attention is derived by a single `AttentionPolicy`:

1. `Completed` when stage is `Completed`.
2. `Paused` when stage is `Paused`.
3. Use a valid explicit attention override when supported by policy.
4. `Dormant` when the idea is not archived and its latest meaningful activity is older than the configured threshold.
5. Otherwise `Active`.

The dormancy threshold belongs in settings, with a sensible default such as 30 days. Store it as a duration, not a hardcoded UI condition.

### 4.6 Relation kinds

```csharp
public enum RelationKind
{
    Branch,
    CombinedInto,
    Related
}
```

- `Branch`: structural ancestry. Exactly one incoming branch parent is allowed per non-root node.
- `CombinedInto`: non-structural cross-link showing that work or insight was brought into another idea.
- `Related`: optional non-structural conceptual link. Defer from the initial UI if it creates visual noise.

The branch graph must remain acyclic. Combine and Related links may cross the tree but cannot redefine project ancestry.

### 4.7 Meaningful events

Persist meaningful events for:

- Capture
- Lifecycle stage change
- Pause
- Resume
- Completion
- Reopen from Completed
- Branch creation
- Direction state change
- Combine relation creation/removal
- Recorded progress update
- Recorded decision
- Intended-outcome change when the user confirms it as meaningful
- Reference or prototype added/removed when useful to continuity
- Archive/restore

Do not create events for:

- Every autosaved keystroke
- Selection changes
- Hover, pan, zoom, or scroll
- Filter changes
- Opening or closing an idea
- Window movement
- Background cache refresh

## 5. Persistence architecture

### 5.1 Strategy

Use SQLite as the authoritative local database with:

- Current-state tables for efficient reads
- An append-only meaningful-event table for continuity
- Operation journal entries for undo/recovery
- Schema migrations
- Transactional commands

This is **not full event sourcing**. Current state is authoritative for the latest record; events preserve meaningful evolution and support timeline presentation.

### 5.2 Suggested tables

```text
ideas
idea_relations
idea_events
idea_references
tags                 (optional first release)
idea_tags             (optional first release)
operation_journal
recovery_drafts
app_settings
schema_info
```

Important columns and indexes:

- Stable text or binary IDs generated in application code
- UTC timestamps
- `revision` on `ideas` for optimistic concurrency
- Index on `ideas(stage, updated_at)`
- Index on `ideas(last_meaningful_activity_at)`
- Index on `idea_relations(from_idea_id, kind)`
- Index on `idea_relations(to_idea_id, kind)`
- Index on `idea_events(project_root_id, occurred_at DESC)`
- Index on `idea_events(idea_id, occurred_at DESC)`
- Unique constraint preventing duplicate branch parent relation

### 5.3 Transaction boundaries

Each domain command executes in one transaction:

- Capture idea + Capture event
- Change stage + StageChanged event
- Create branch + Branch relation + source event + branch Capture/Branched event
- Combine branches + CombinedInto relation + events on relevant ideas
- Add managed attachment + reference row only after the file copy is durable

On failure, none of the domain changes become visible as committed state.

### 5.4 Attachments and references

Use two modes:

1. **Managed attachment** — copied into the app's local data directory. The app owns its lifecycle.
2. **External link** — stores a file path or URL without taking ownership.

Recommended managed layout:

```text
ApplicationData.LocalFolder/
  database/ideaboard.db
  attachments/{ideaId}/{referenceId}/{safeFileName}
  backups/{timestamp}/
  recovery/
  logs/
```

Never infer that an external file can be deleted. Missing external files remain represented with a `Missing` state and can be relocated.

### 5.5 Backups

- Create a rolling backup before schema migrations.
- Provide manual Export Backup and Restore Backup.
- Prefer SQLite backup APIs or a coordinated checkpoint/copy; do not copy a live database blindly.
- Include managed attachments and a manifest.
- Validate manifest and schema before replacing active data.
- Restore through a staged location, then atomically swap when validation succeeds.

## 6. Application services and ports

### Repositories and queries

```csharp
public interface IIdeaRepository { /* command persistence */ }
public interface IIdeaQueryService { /* board, focus, search projections */ }
public interface IProjectGraphQuery { /* roots, descendants, paths, edges */ }
public interface ITimelineQuery { /* paged events by project and type */ }
```

Separate write repositories from read projections when it improves query clarity, but do not introduce distributed CQRS infrastructure.

### Domain/application services

- `IdeaLifecycleService`
- `ProjectLineageService`
- `AttentionPolicy`
- `MeaningfulEventFactory`
- `BranchIdeaHandler`
- `CombineIdeasHandler`
- `UndoService`
- `RecoveryDraftService`
- `SearchService`
- `GraphLayoutService`
- `AttachmentService`
- `BackupService`
- `ImportExportService`
- `WindowSessionService`
- `IClock`
- `IIdGenerator`

### Platform adapters

- File and folder pickers
- URI launcher
- Reveal-in-folder/open-file behavior
- Window bounds and display information
- OS theme and high contrast
- App lifecycle and activation
- Clipboard only if explicitly introduced later

Keep platform checks isolated. Feature models should not branch on operating system.

## 7. MVUX presentation architecture

### 7.1 Shell model

`AppShellModel` owns application-wide transient state:

- Current primary view: Board, Map, Timeline
- Selected project root for Map and Timeline
- Active attention filters
- Search query
- Current focused idea ID
- Overlay stack
- Global save/connection state
- Last focus restoration target
- Window session projection

It consumes repository/query change streams and composes feature models.

### 7.2 Feature models

Recommended feature boundaries:

- `StageBoardModel`
- `QuickCaptureModel`
- `IdeaFocusModel`
- `ProjectMapModel`
- `ProjectTimelineModel`
- `BranchComposerModel`
- `CombineIdeasModel`
- `ReferenceManagerModel`
- `CommandPaletteModel`
- `RecoveryModel`
- `SettingsModel`

Each model exposes immutable state and named inputs. Views do not call repositories directly.

### 7.3 Shared source of truth

Board, Map, Timeline, and Focus should observe the same committed change feed. Avoid maintaining separate editable copies of an idea in each view.

For text editing:

- The focus editor may hold a local draft.
- Draft changes debounce into a Save command.
- On commit, repository state updates and all projections receive the same revision.
- If the current stored revision changed unexpectedly, invoke conflict handling rather than last-write-wins silently.

### 7.4 Transient versus durable state

**Durable**

- Idea text and continuity fields
- Stage and direction state
- Branch/combine relationships
- Meaningful events
- References
- Archive state
- User settings with long-term meaning

**Transient/session**

- Hover and pressed states
- Current drag item and target lane
- Map pan/zoom
- Scroll offsets
- Open flyout/dialog
- Selected timeline event
- In-progress animation
- Provisional text before autosave
- Undo toast visibility

Some session state may be persisted for continuity, but it must not enter domain history.

## 8. Navigation and window model

### Primary shell

Use one main desktop window for the first release.

- Top bar: product identity, view switcher, project selector where relevant, filters, search, capture.
- Main content: Board, Map, or Timeline.
- Focus workspace: right-side overlay on wide layouts; full-surface on constrained layouts.

Switching primary views should not construct unrelated navigation pages that lose scroll and selection. Treat Board, Map, and Timeline as modes within the shell.

### Secondary navigation

Use Uno.Extensions navigation for true destinations such as:

- Settings
- Recovery center
- Import/export
- About/diagnostics
- Optional Design Gallery in debug builds

### Deep links

Define internal route values early even if external protocol activation is deferred:

```text
ideaboard://idea/{ideaId}
ideaboard://project/{rootId}/map
ideaboard://project/{rootId}/timeline
```

This gives notifications, search, and future OS integration one consistent addressing scheme.

## 9. Board implementation

### Data shape

Query board cards grouped by stage with a stable sort policy:

1. Explicit manual order within stage, if supported
2. Pinned ideas
3. Most recently meaningful activity
4. Creation order as tie breaker

Do not sort by rendered index alone. Persist ordering keys if manual reorder within a lane is added.

### UI structure

- Horizontal stage rail with one `StageLane` per lifecycle stage
- Virtualized item presentation inside each lane where feasible
- A lane is a semantic group, not a separate navigation page
- Empty lanes remain visible to preserve lifecycle orientation
- Counts are subdued navigational information, not performance metrics

### Drag-and-drop

Pointer drag is an input adapter for `MoveIdeaToStageCommand`.

- Begin after movement threshold or explicit grip gesture.
- Render a lightweight drag preview.
- Highlight valid target lane.
- Reject invalid targets before commit.
- Optimistically animate placement only after command acceptance.
- Persist atomically.
- On failure, return card to source and expose Retry.

Keyboard and menu paths call the same command.

## 10. Focus workspace implementation

The Focus workspace is a selected-idea projection, not a separate copy of the idea.

Sections:

- Hero: title, stage, direction, project lineage, updated time
- Resume panel: latest work, last decision, next step
- Overview: summary and intended outcome
- Activity: meaningful history
- Lineage: parent, branches, combine links
- References
- Optional project-specific Map and Timeline shortcuts

Use progressive disclosure. The resume panel stays visually prominent; history and references may scroll beneath it.

### Autosave

- Text input updates a local draft immediately.
- Save after a short idle debounce and on focus loss.
- Coalesce concurrent field edits into one command when possible.
- Show `Editing`, `Saving`, `Saved`, or `Save failed`.
- Do not use a misleading permanent “Saved” badge; allow it to settle into a quiet status.
- Preserve unsaved text in recovery storage if a durable save fails or the process closes unexpectedly.

## 11. Project Map architecture

### Query

Given a root ID:

1. Validate that it resolves to the actual root.
2. Load root and every descendant through Branch relations.
3. Load combine links where both endpoints are in the family; optionally include incoming external combines in an auxiliary section.
4. Return a stable graph projection.

`All projects` produces multiple root trees separated into lanes or clusters. A selected project produces one centered lineage.

### Layout

Use a deterministic left-to-right rooted-tree layout:

- Root at depth 0
- Children at depth +1
- Siblings ordered by creation date or explicit order
- Reserve vertical space for subtrees
- Rejected branches remain in place with subdued treatment
- Combine links route as cross-links and do not influence ancestry layout

Layout should be performed by a testable `GraphLayoutService`, not by ad hoc XAML measurements.

### Rendering

Recommended hybrid:

- **Edges:** custom `SKCanvasElement` for efficient bezier paths, dashed/solid treatment, arrowheads, and hit-test metadata.
- **Nodes:** XAML controls placed on a zoomable surface so they remain accessible, focusable, and templateable.
- **Overlay:** selection ring, keyboard focus, and context actions in XAML.

Avoid rendering all node text directly into Skia; it would complicate accessibility, focus, text scaling, and templating.

### Viewport

A small view-owned controller may manage:

- Scale
- Translation
- Pointer pan state
- Fit-to-project
- Animated centering
- Content bounds

Persist the viewport per project as session preference, not domain state.

## 12. Timeline architecture

### Query projection

Timeline events are retrieved by:

- All projects or one root project
- Event-type filter
- Optional date range
- Descending or ascending order
- Page/cursor

Each entry contains sufficient display context so the view does not perform N+1 idea queries.

### Presentation

- Group by calendar date, with relative labels only as secondary copy.
- Show idea title, event title, detail, stage/direction metadata, and branch path when needed.
- Selecting an event opens its idea and can scroll/highlight the relevant history item.
- Keep rejected and paused branch events visible unless filters exclude them.

Virtualize or page the event stream. Do not load an unbounded event history into the visual tree.

## 13. Search and command architecture

Use a local search index or efficient SQLite full-text search when dataset size warrants it.

Searchable fields:

- Title
- Summary
- Intended outcome
- Last worked on
- Last decision
- Next step
- Meaningful event text
- Reference display names

Search results should identify:

- Idea title
- Stage and attention state
- Project root
- Matching excerpt
- Branch path

The command palette combines navigation and actions but does not bypass validation. Commands invoke the same application handlers as visible UI.

## 14. Undo and redo

Implement command-level undo for recent reversible operations:

- Move stage
- Edit continuity fields
- Create branch, while safe and before dependent work
- Change direction state
- Add/remove relation
- Add/remove reference
- Archive/restore

Use an operation journal containing:

- Operation ID
- Command type
- Before snapshot or inverse command payload
- Affected IDs and revisions
- Timestamp
- Undo eligibility

Do not promise undo for destructive file operations unless the file is retained in a recovery area. Clear or invalidate journal entries when later operations make inversion unsafe.

## 15. Concurrency and revision handling

Even local desktop state can race due to autosave, multiple windows in the future, background imports, or rapid commands.

- Every idea has a revision.
- Commands specify expected revision when modifying user text.
- Repository updates use `WHERE id = ? AND revision = ?`.
- A zero-row update creates a conflict result.
- The first release can present Reload Latest, Keep My Draft, and Review Changes rather than implementing automatic text merge.

Do not silently overwrite a newer committed revision.

## 16. Performance

### Targets

Use product-specific budgets and test them continuously. Initial engineering targets:

- Interactive shell after launch without a blocking full-history load
- Smooth board scrolling with at least 1,000 ideas
- Single-project map usable with 250 nodes and 300 relations
- Timeline paging with at least 10,000 events
- Capture-to-visible-card perception effectively immediate after local commit

Exact millisecond budgets should be measured on agreed baseline hardware and recorded in the test plan.

### Practices

- Prefer compiled `x:Bind`.
- Keep visual trees shallow.
- Virtualize repeated content.
- Query projections rather than loading entire aggregates.
- Cache project ancestry and invalidate on branch changes.
- Perform graph layout and large queries off the UI thread.
- Cancel obsolete map/timeline queries when selection changes.
- Use lightweight card templates and defer reference previews.
- Profile before adding manual caching.

## 17. Accessibility

- Use semantic XAML controls wherever possible.
- Give every card and node an accessible name containing title, stage, direction, and position/context.
- Expose stage lanes as groups with counts.
- Announce successful stage moves, branch creation, combine, undo, and save failure.
- Preserve a visible keyboard focus indicator independent of selection.
- Support Windows high contrast through theme resources; do not encode meaning through color alone.
- Respect text scaling and avoid fixed-height text containers.
- Provide reduced-motion behavior.
- Keep map nodes keyboard traversable in logical tree order; expose parent/child relationship in accessible help text.
- Provide a non-spatial lineage list as an equivalent path to every map action.

## 18. Logging and diagnostics

Use structured local logging with privacy-conscious defaults.

Log:

- Startup and version
- Migration outcomes
- Command failures
- Persistence duration and errors
- Map layout failures
- Attachment availability errors
- Recovery actions
- Unhandled exceptions

Do not log user idea text, file contents, URLs, or paths by default. Use IDs and error categories. Provide an explicit diagnostics export that previews what will be included.

## 19. Packaging and updates

Support the publishing modes appropriate to the chosen desktop platforms. For Windows, evaluate packaged installer, single-file deployment, and ClickOnce according to distribution needs. Validate macOS and Linux packaging separately if they are release targets.

Release pipeline should:

1. Restore with locked dependencies.
2. Build Release.
3. Run unit/integration tests.
4. Apply analyzers.
5. Produce per-platform artifacts.
6. Install to a clean environment.
7. Run smoke tests against a seeded and migrated database.
8. Sign/notarize where required.
9. Produce checksums and release notes.

## 20. Security and privacy

- Local data remains local unless the user explicitly exports or opens an external link.
- Sanitize imported filenames and prevent path traversal.
- Validate backup manifests and database shape.
- Do not execute attached files.
- Confirm before opening non-HTTP URI schemes.
- Escape user text in any HTML export.
- Make deletion scope explicit: idea only, descendants, managed attachments, external links.
- Provide a clear local-data location and delete-data workflow.

## 21. Open decisions to resolve before implementation

These do not require user clarification now, but the product team should decide them during Milestone 0:

- Default dormancy threshold and whether it is global or per project
- Whether manual card ordering is included in the first release
- Whether multiple branches may be Active simultaneously
- Whether `Related` relationships are exposed in the first release
- Whether deleting a root is allowed when descendants exist, or archive-only is enforced
- Whether Completed ideas can return directly to any active stage or only the previous stage
- Whether managed attachments are copied by default or linked by default
- Initial supported OS distribution matrix
- Exact backup retention policy

Record final choices in ADRs and update the state matrix.
