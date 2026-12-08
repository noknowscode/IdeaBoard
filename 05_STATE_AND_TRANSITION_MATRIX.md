# State and Transition Matrix

## 1. Purpose

This document is the canonical behavioral reference for persistent domain state and transient interface state. UI implementations must call domain/application policies rather than reproducing these rules in control event handlers.

When a prototype animation or visual suggests behavior that conflicts with this matrix, this matrix wins until the product team records a deliberate change.

## 2. State dimensions

An idea's visible condition is composed from independent dimensions. Do not flatten them into one overloaded status enum.

| Dimension | Values | Durable? | Source |
|---|---|---:|---|
| Lifecycle stage | Captured, Exploring, Shaping, Prototyping, Building, Paused, Completed | Yes | User command/policy |
| Direction state | Candidate, Active, Rejected | Yes | User command/policy |
| Attention state | Active, Paused, Dormant, Completed | Derived, optional override | Policy |
| Project position | Root or descendant depth/path | Derived | Branch relations |
| Archive state | Current, Archived | Yes | User command |
| Save state | Idle, Dirty, Saving, SavedRecently, Failed, Conflict | No, except recovery draft | Presentation/repository |
| Selection state | Unselected, Selected | No | Shell/view |
| Focus state | NotFocused, KeyboardFocused | No | UI framework |
| Drag state | Idle, Pressed, Dragging, OverValid, OverInvalid, Committing, Reverting | No | Board view |
| Reference availability | Available, Missing, Copying, CopyFailed, Unsupported, OpenFailed | Mixed | Storage adapter |

## 3. Lifecycle states

### Captured

**Meaning:** The thought exists but has not been deliberately explored.

**Expected content:** title; optional seed note.

**UI:** earliest stage lane; no penalty for missing outcome or next step.

### Exploring

**Meaning:** Possibilities, references, and questions are being gathered.

**Expected content:** enough context to describe the area of exploration.

**UI:** supports branches and references prominently.

### Shaping

**Meaning:** The intended outcome, constraints, and chosen direction are becoming clear.

**Expected content:** intended outcome and meaningful decision context encouraged.

### Prototyping

**Meaning:** A testable representation or experiment is being made.

**Expected content:** current experiment and what it should prove.

### Building

**Meaning:** The chosen direction is becoming a real deliverable.

**Expected content:** concrete next step and current work context.

### Paused

**Meaning:** Work is intentionally suspended, but the idea remains viable or worth preserving.

**Expected content:** pause rationale and suggested resume stage encouraged.

**Important:** Paused is a lifecycle stage because it is intentionally chosen. It is not equivalent to Dormant.

### Completed

**Meaning:** The intended outcome was achieved or the idea reached a deliberate terminal conclusion.

**Expected content:** outcome note encouraged.

**Important:** Completed remains reopenable and inspectable.

## 4. Lifecycle transition table

Legend:

- **Allowed:** direct transition.
- **Allowed with metadata:** direct transition with payload retained for continuity.
- **Discouraged but allowed:** valid because the workflow is flexible; UI may ask for a reason.
- **No-op:** source equals target.

| From \ To | Captured | Exploring | Shaping | Prototyping | Building | Paused | Completed |
|---|---|---|---|---|---|---|---|
| Captured | No-op | Allowed | Discouraged but allowed | Discouraged but allowed | Discouraged but allowed | Allowed with metadata | Allowed with metadata |
| Exploring | Allowed | No-op | Allowed | Allowed | Discouraged but allowed | Allowed with metadata | Allowed with metadata |
| Shaping | Allowed | Allowed | No-op | Allowed | Allowed | Allowed with metadata | Allowed with metadata |
| Prototyping | Allowed | Allowed | Allowed | No-op | Allowed | Allowed with metadata | Allowed with metadata |
| Building | Allowed | Allowed | Allowed | Allowed | No-op | Allowed with metadata | Allowed with metadata |
| Paused | Allowed | Allowed | Allowed | Allowed | Allowed | No-op | Allowed with metadata |
| Completed | Allowed with metadata | Allowed with metadata | Allowed with metadata | Allowed with metadata | Allowed with metadata | Allowed with metadata | No-op |

The workflow is intentionally non-linear. The system should allow returning to earlier stages because learning can invalidate assumptions.

### Transition payload

A stage transition records:

- Old stage
- New stage
- Timestamp
- Optional rationale
- Operation ID
- Previous active stage when entering Paused or Completed
- Invocation source for diagnostics only, not history text

### Event title examples

- `Moved to Exploring`
- `Returned to Shaping`
- `Paused`
- `Resumed in Prototyping`
- `Completed`
- `Reopened in Building`

The event factory decides language from old/new state; views do not compose it independently.

## 5. Direction-state transitions

| From \ To | Candidate | Active | Rejected |
|---|---|---|---|
| Candidate | No-op | Allowed | Allowed with rationale optional |
| Active | Allowed | No-op | Allowed with rationale optional |
| Rejected | Allowed with reconsideration event | Allowed with reconsideration event | No-op |

Rules:

- Root ideas default to Active and may be treated as always Active unless product testing shows root direction state is useful.
- Branches default to Candidate.
- Rejected is non-destructive and reversible.
- Direction state does not automatically change lifecycle stage.
- Optional combined command may reject and pause a branch atomically, but both changes and both event meanings must remain visible.
- If the product later enforces one Active branch per project, activation must be an explicit multi-idea transaction that demotes the prior branch to Candidate; do not silently reject it.

## 6. Attention-state derivation

Pseudocode:

```text
if archived:
    not included in normal attention filters
else if stage == Completed:
    Completed
else if stage == Paused:
    Paused
else if valid explicit override exists:
    override
else if now - lastMeaningfulActivityAt >= dormancyThreshold:
    Dormant
else:
    Active
```

### Meaningful activity updates the dormancy clock

Updates occur for:

- Capture
- Stage transition
- Recorded progress
- Recorded decision
- Branch creation on source and branch
- Direction change
- Combine
- Reference/prototype addition when event-worthy
- Intended-outcome change confirmed as meaningful
- Resume/reopen

Ordinary viewing, selection, filter changes, or autosaving minor wording does not reset dormancy unless product policy explicitly treats the edit as meaningful.

### Dormancy UI behavior

- Dormant appears as a filterable attention state.
- It does not move the idea to another lane.
- Opening a Dormant idea does not clear it.
- A meaningful commit recalculates it to Active.
- User may optionally set a temporary `Keep Active` override with expiry if included; defer this override from first release unless needed.

## 7. Project and lineage rules

### Root resolution

```text
Root(idea):
  follow incoming Branch parent until none exists
```

Validation must prevent cycles so this traversal terminates.

### Project family

```text
Family(root):
  root + transitive descendants through outgoing Branch relations
```

### Branch relation invariants

- A root has no incoming Branch relation.
- A non-root has exactly one incoming Branch relation.
- Branch graph is acyclic.
- Branch creation never changes the source's parent.
- Combine and Related links do not affect root resolution.
- Deleting a parent cannot orphan children silently.

### Project selector behavior

| Selection | Map projection | Timeline projection |
|---|---|---|
| All projects | Every current root plus configured descendant depth/full cluster strategy | Events from every current project |
| Root project | Root plus every descendant | Events for root plus every descendant |
| Archived root in archive mode | Archived family | Archived family events |
| Missing/deleted root | Clear selection, show unavailable notice, fall back to All projects |

Map and Timeline share the selected root ID. Board does not inherit this filter in first release.

## 8. Combine relation rules

A `CombinedInto(A, B)` means A contributed to B.

Validation:

- A and B exist.
- A ≠ B.
- Both are current or both are in an allowed archive context.
- Duplicate active relation A → B does not exist.
- Cross-project combine is disabled in first release unless explicitly added later.
- A reciprocal B → A relation is allowed only with a warning because it may be semantically confusing; first-release recommendation is to reject reciprocal duplicates unless rationale differentiates them.
- Relation never reparents either node.

Removal:

- Removes the active relation.
- Adds a meaningful `Combine relationship removed` event only when continuity would benefit; otherwise keep an operation journal entry without timeline noise. Recommended: create event because the map/history meaning changed.

## 9. Archive and delete transitions

### Idea archive within a project

First-release recommendation: archive at project-family level rather than allowing a parent or middle node to disappear from the lineage.

| Action | Result |
|---|---|
| Archive root | Root and all descendants marked Archived in one transaction |
| Restore root | Entire family restored, preserving all stages/directions |
| Archive branch only | Deferred or permitted only if map retains an archived placeholder; avoid first release |
| Delete family | Permanent removal through Recovery/Archive management after backup/confirmation |

### Delete family behavior

- Remove references and rows transactionally where possible.
- Managed files move to temporary recovery/trash before final cleanup.
- External files are untouched.
- Delete cannot be undone after recovery retention expires.
- Timeline events are removed with the family only during permanent deletion.

## 10. Meaningful-event matrix

| Operation | Creates event? | Event target(s) | Updates meaningful activity? |
|---|---:|---|---:|
| Capture | Yes | New idea | Yes |
| Edit title | No by default | — | No by default |
| Edit summary | No by default | — | No by default |
| Change intended outcome | Yes when confirmed meaningful | Idea | Yes |
| Edit Last Worked On | No automatically | — | No; use Record Progress for history |
| Edit Last Decision | No automatically | — | No; use Record Decision for history |
| Edit Next Step | No automatically | — | Optional; recommended No |
| Record progress | Yes | Idea | Yes |
| Record decision | Yes | Idea | Yes |
| Change stage | Yes | Idea | Yes |
| Pause | Yes | Idea | Yes |
| Resume | Yes | Idea | Yes |
| Complete | Yes | Idea | Yes |
| Reopen | Yes | Idea | Yes |
| Create branch | Yes | Source and branch | Yes for both |
| Change direction | Yes | Branch | Yes |
| Combine | Yes | Source and destination | Yes for both |
| Add URL reference | Optional by type/settings | Idea | If event created |
| Add prototype/file | Yes by default | Idea | Yes |
| Remove reference | Yes when meaningful | Idea | Optional |
| Open reference | No | — | No |
| Archive/restore | Yes | Root/project | Yes |
| Filter/select/open/close | No | — | No |

## 11. Save-state machine

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Dirty: Local edit
    Dirty --> Saving: Debounce / blur / Ctrl+S
    Saving --> SavedRecently: Commit succeeds
    SavedRecently --> Idle: Feedback settles
    Saving --> Failed: Commit fails
    Failed --> Saving: Retry
    Failed --> Dirty: User continues editing
    Saving --> Conflict: Revision mismatch
    Conflict --> Idle: Reload latest
    Conflict --> Dirty: Keep/review draft
    Dirty --> Idle: Cancel local edit
```

Rules:

- `SavedRecently` is transient.
- A workspace can close with a durable recovery draft, but it must not claim committed Saved.
- Failed and Conflict remain actionable until resolved or explicitly moved to Recovery.

## 12. Quick-capture state machine

```mermaid
stateDiagram-v2
    [*] --> Closed
    Closed --> Editing: Open
    Editing --> ValidationError: Submit invalid
    ValidationError --> Editing: Input changes
    Editing --> Submitting: Submit valid
    Submitting --> Succeeded: Transaction succeeds
    Succeeded --> Closed: Dialog closes
    Submitting --> SaveFailed: Transaction fails
    SaveFailed --> Submitting: Retry
    SaveFailed --> Closed: Close with recovery retained
    Editing --> Closed: Cancel
```

Validation:

- Trimmed title length > 0.
- Title maximum defined centrally, suggested 200 characters.
- Seed note maximum should protect storage/UI, suggested 20,000 characters, not artificially tiny.
- Duplicate titles are allowed.

## 13. Drag-and-drop state machine

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Pressed: Pointer down on draggable area
    Pressed --> Idle: Release below threshold
    Pressed --> Dragging: Movement threshold crossed
    Dragging --> OverValid: Enter valid lane
    Dragging --> OverInvalid: Enter invalid region/lane
    OverValid --> Dragging: Leave lane
    OverInvalid --> Dragging: Leave invalid target
    Dragging --> Idle: Escape / cancel
    OverInvalid --> Idle: Drop rejected
    OverValid --> Committing: Drop
    Committing --> Idle: Commit succeeds
    Committing --> Reverting: Commit fails
    Reverting --> Idle: Source restored
```

Rules:

- Domain state changes only in Committing after validation.
- Source placeholder exists only while dragging/committing.
- Failure announces rollback.
- Starting drag never opens Focus.

## 14. Focus-workspace states

### Data state

| State | UI |
|---|---|
| Closed | No focus surface |
| Opening | Selection established; loading skeleton if required |
| Loaded | Editable content |
| NotFound | Unavailable message, close/back |
| ReadOnly | Content visible; mutations disabled with reason |
| Error | Retry and Recovery actions |
| Closing | Draft flush/recovery decision in progress |

### Layout state

- SideOverlay
- FullSurface

### Nested surface priority

From highest to lowest:

1. Blocking recovery/migration choice
2. Modal dialog: Branch, Combine, destructive confirm
3. Context menu/flyout
4. Command palette
5. Focus workspace
6. Primary view

Escape closes/cancels only the highest applicable surface or edit state.

## 15. Selection and focus combinations

Valid combinations:

- Card Selected + not keyboard focused because Focus is in workspace
- Card Selected + keyboard focused before opening
- Map node Selected + another toolbar control focused
- Timeline event Highlighted + focus in Focus History

Invalid assumptions:

- Selected means keyboard focused
- Keyboard focused means Focus workspace must be open
- Hover means selected

Visual states must allow independent composition.

## 16. Board states

| State | Condition | Primary action |
|---|---|---|
| Loading | Initial query pending | None; shortcut capture may remain available if storage ready |
| FirstRunEmpty | No current ideas and no filters | Capture your first idea |
| HasIdeas | Visible result count > 0 | Open/capture/filter |
| FilteredEmpty | Ideas exist but none match attention filters | Reset filters |
| ReadOnly | Repository unavailable for writes | Browse; choose data location/recover |
| Error | Query failed | Retry / Recovery |
| Dragging | Drag state active | Valid drop/cancel |

## 17. Map states

| State | Condition | Behavior |
|---|---|---|
| NoProjects | No current roots | Capture action |
| AllProjectsLoading | All-project graph query/layout pending | Preserve toolbar, show progress |
| AllProjectsReady | Multiple root clusters | Root selection isolates project |
| SingleProjectLoading | Root family pending | Preserve project selector |
| RootOnly | Family contains one idea | Center root; offer Branch |
| SingleProjectReady | Nodes/edges available | Full interaction |
| LayoutFailed | Query succeeded, layout failed | Show lineage list + Retry |
| QueryFailed | Data query failed | Error + Retry/Recovery |
| EmptyAfterArchiveFilter | Context excludes all | Explain and reset |

Project change cancels obsolete query/layout work. Late results for the previous selection are ignored.

## 18. Timeline states

| State | Condition | Behavior |
|---|---|---|
| NoEvents | No meaningful events in scope | Explain; capture/record progress as relevant |
| LoadingInitial | First page pending | Skeleton rows with stable header |
| Ready | Events visible | Activate/filter/page |
| FilteredEmpty | Events exist but filters exclude all | Reset event filters |
| LoadingEarlier | Existing events stay visible | Progress on Load earlier |
| NewEventsAvailable | User is away from newest edge | Show count/jump action |
| Error | Query/page failed | Keep loaded events, Retry failed page |

## 19. Reference-state transitions

### Managed file

```text
Selecting → Copying → Available
                 ↘ CopyFailed → Retrying → Available
```

The reference row is committed only when copy is durable, or it is explicitly stored as a failed recovery operation rather than a normal available reference.

### External file

```text
Available → Missing → Relocated → Available
                   ↘ Removed
```

Opening failure may set `OpenFailed` as transient feedback without changing durable availability if the file still exists.

### URL

- Syntactically valid/invalid at creation.
- Reachability is not guaranteed or continuously monitored.
- Failed browser launch is transient; do not mark URL permanently unavailable solely from one launch failure.

## 20. Undo eligibility matrix

| Operation | Undo | Conditions |
|---|---:|---|
| Text field commit | Yes | No conflicting later edit on same field/revision |
| Stage move | Yes | Idea still exists and no dependent transition invalidates inverse |
| Record progress | Yes | Event and coupled continuity changes still latest compatible operation |
| Record decision | Yes | Same |
| Create branch | Yes, limited | Branch has no dependent children/events/references beyond creation operation |
| Direction change | Yes | No later direction change |
| Combine | Yes | Relation still exists and no dependent reference deletion |
| Add reference | Yes | Managed file can be moved to recovery safely |
| Remove reference | Yes | Metadata/file recoverable |
| Archive project | Yes | Family not modified in archived state incompatibly |
| Permanent delete | No after confirmation | Backup/recovery restore is separate, not ordinary Undo |

When an operation becomes ineligible, remove it from the active undo stack and explain if user attempts stale Undo.

## 21. Invalid domain combinations

The repository/domain layer must reject:

- `Stage=Completed` with derived `Attention=Active`
- `Stage=Paused` with derived `Attention=Dormant`
- Root with an incoming Branch relation
- Non-root with more than one incoming Branch relation
- Branch cycle
- Branch relation from idea to itself
- Combine relation from idea to itself
- Duplicate active same-direction combine relation
- Reference belonging to a nonexistent idea
- Event belonging to a nonexistent idea, except retained tombstone design explicitly introduced later
- Project root ID in event that does not match root resolution at event time, unless historical reparenting is supported later
- Editing an archived idea outside an explicit restore/edit-archive workflow
- Successful save state with an uncommitted dirty draft

## 22. Event ordering and time

- Store `OccurredAt` in UTC.
- Use a stable event ID or sequence as a tie-breaker.
- Timeline order is `(OccurredAt DESC, Sequence DESC)` by default.
- User-edited historical dates are deferred; first release records actual operation time.
- Display local time using the user's current timezone.
- Relative labels never replace the accessible absolute timestamp.

## 23. Invariants after every command

After a successful command:

1. All referenced IDs exist.
2. Branch graph is acyclic.
3. Every idea resolves to exactly one root.
4. Current-state revision increments exactly once per affected idea.
5. Coupled meaningful events share the operation ID.
6. Query projections can be rebuilt from current tables and relations.
7. Attention state derives deterministically from committed values and clock.
8. Managed references point inside the permitted storage root.
9. Undo entry, if any, corresponds to the committed operation.
10. UI receives one coherent change notification after transaction commit.

## 24. Policy test matrix

At minimum, automated tests must cover:

- Every cell in the lifecycle table
- Every direction transition
- Attention derivation at threshold boundary
- Pause/resume default target
- Complete/reopen default target
- Deep project-family traversal
- Cycle rejection
- Combine validation
- Archive family behavior
- Event/no-event rules
- Undo eligibility invalidation
- Revision conflict
- Transaction rollback after each intermediate failure point
- Map/Timeline project selector synchronization
