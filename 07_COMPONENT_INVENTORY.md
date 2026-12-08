# XAML Component Inventory

## 1. Purpose

This inventory defines component boundaries for the Uno implementation. It is not a mandate to create a custom control for every visual element. Prefer composition and data templates until a reusable component needs templating, visual states, keyboard behavior, or an explicit contract.

Public component APIs should expose domain-neutral presentation data and commands. Controls must not call repositories.

## 2. Naming conventions

- Views: `*View`
- Full destinations: `*Page`
- Reusable templated controls: descriptive noun, such as `IdeaCard`
- Dialog content: `*DialogContent`
- Adorners/overlays: `*Adorner`
- Presentation records: `*ViewData` or `*Item`
- Commands: imperative application command names
- Visual states: semantic PascalCase names
- Template parts: `PART_*`

## 3. Application shell

### `AppShellView`

**Responsibility**

- Composes top bar, primary view host, overlay host, notifications, and recovery banner.
- Owns no domain mutation logic.

**Inputs**

- Current primary view
- Project selector state
- Filters
- Save/global error state
- Focused idea projection
- Overlay stack

**Commands**

- Switch primary view
- Open capture
- Open search/commands
- Select project
- Change filters
- Close top overlay

**Visual states**

- `BoardMode`
- `MapMode`
- `TimelineMode`
- `FocusOverlayOpen`
- `FocusFullSurfaceOpen`
- `ModalOpen`
- `RecoveryRequired`

### `AppTopBar`

**Responsibility**

- Stable navigation and global actions.

**Elements**

- Product identity
- `PrimaryViewSwitcher`
- `ProjectPicker`
- `AttentionFilterControl`
- Search button
- New Idea button

**Visual states**

- `Wide`
- `Compact`
- `ProjectContextVisible`
- `ProjectContextHidden`
- `FiltersExpanded`
- `FiltersCollapsed`

### `PrimaryViewSwitcher`

**Properties**

- `SelectedView`
- `IsEnabled`

**Commands/events**

- `SelectionChangedCommand`

**Accessibility**

- Expose as tabs or a radio group with Board, Map, Timeline.
- Announce selected view.

## 4. Board components

### `StageBoardView`

**Responsibility**

- Displays all stage lanes, horizontal scroll, board empty/filter states, and drag coordination.

**Inputs**

- Ordered stage collection
- Current selection
- Drag state
- Filter summary

**Commands**

- Open idea
- Move idea
- Capture idea
- Reset filters

**Visual states**

- `HasIdeas`
- `EmptyBoard`
- `FilteredEmpty`
- `Dragging`
- `Loading`
- `Error`

### `StageLane`

Prefer a templated control when sticky header, drop states, and keyboard group semantics need reuse.

**Properties**

- `Stage`
- `Title`
- `Description`
- `Count`
- `ItemsSource`
- `IsDropTarget`
- `DropValidity`

**Commands**

- `OpenIdeaCommand`
- `MoveIdeaCommand`
- `CaptureInStageCommand` if later supported

**Visual states**

Group `CommonStates`:

- `Normal`
- `PointerOver`

Group `DropStates`:

- `NoDrag`
- `ValidDropTarget`
- `InvalidDropTarget`
- `DropCommitted`

Group `ContentStates`:

- `HasItems`
- `Empty`

**Template parts**

- `PART_Header`
- `PART_ItemsPresenter`
- `PART_EmptyPresenter`
- `PART_DropIndicator`

### `IdeaCard`

A templated control or `ContentControl` with a canonical data template.

**Properties**

- `IdeaId`
- `Title`
- `Summary`
- `ContinuityCue`
- `Stage`
- `AttentionState`
- `DirectionState`
- `ProjectAccentBrush`
- `UpdatedLabel`
- `BranchCount`
- `IsSelected`
- `IsDragging`
- `IsMenuOpen`

**Commands**

- `OpenCommand`
- `BeginDragCommand`
- `MoveToStageCommand`
- `BranchCommand`
- `ToggleDirectionCommand`
- `ArchiveCommand`

**Visual states**

Group `CommonStates`:

- `Normal`
- `PointerOver`
- `Pressed`
- `Disabled`

Group `SelectionStates`:

- `Unselected`
- `Selected`

Group `AttentionStates`:

- `Active`
- `Paused`
- `Dormant`
- `Completed`

Group `DirectionStates`:

- `RootOrActive`
- `Candidate`
- `Rejected`

Group `DragStates`:

- `NotDragging`
- `DragSource`
- `DragPreview`

**Template parts**

- `PART_AccentMarker`
- `PART_Title`
- `PART_Summary`
- `PART_ContinuityCue`
- `PART_Metadata`
- `PART_ContextButton`
- `PART_SelectionIndicator`

**Accessibility value example**

> Idea Board prototype. Prototyping. Active branch. Next step: test the focus-to-map transition. Updated today. Card 2 of 5 in Prototyping.

### `IdeaDragAdorner`

**Responsibility**

- Pointer-following visual preview and source placeholder.

**Inputs**

- Card preview data
- Pointer position
- Validity

**Rules**

- Not focusable
- Not represented in automation tree
- Never owns commit logic

### `BoardFilterSummary`

- Shows active filters when the filter control is collapsed.
- Offers clear-all action.
- Uses plain language such as “Showing Active and Paused.”

## 5. Project/filter components

### `ProjectPicker`

**Properties**

- `Projects`
- `SelectedRootId`
- `IncludeAllProjectsOption`
- `IsSearchable`
- `IsBusy`

**Commands**

- `SelectProjectCommand`
- `ClearProjectCommand`

**Item content**

- Root title
- Branch count
- Optional updated date

**Visual states**

- `AllProjects`
- `SingleProject`
- `Loading`
- `NoProjects`
- `Error`

### `AttentionFilterControl`

**Properties**

- Active selection set
- Counts by attention state, if shown
- Compact mode

**Commands**

- Toggle state
- Select all/reset

**Accessibility**

- Multi-select semantics
- Announce resulting item count through a separate live region

## 6. Focus workspace components

### `IdeaFocusWorkspace`

**Responsibility**

- Coordinates focused-idea header, resume context, sections, editing, and local save state.

**Inputs**

- `IdeaFocusViewData`
- Selected section
- Draft state
- Save state
- Layout mode

**Commands**

- Close/back
- Edit fields
- Change stage
- Change direction
- Record progress
- Record decision
- Branch
- Combine
- Add reference
- Navigate lineage
- Retry save

**Visual states**

Group `LayoutStates`:

- `SideOverlay`
- `FullSurface`

Group `DataStates`:

- `Loading`
- `Loaded`
- `NotFound`
- `Error`

Group `SaveStates`:

- `Idle`
- `Dirty`
- `Saving`
- `SavedRecently`
- `SaveFailed`
- `Conflict`

Group `OverlayStates`:

- `NoNestedOverlay`
- `FlyoutOpen`
- `DialogOpen`

**Template parts**

- `PART_Header`
- `PART_ResumePanel`
- `PART_SectionSwitcher`
- `PART_SectionHost`
- `PART_SaveStatus`
- `PART_ErrorBar`

### `IdeaFocusHeader`

**Content**

- Close/back
- Project breadcrumb
- Editable title
- Stage selector
- Direction chip
- Updated/save status
- Overflow menu

**Visual states**

- `ViewTitle`
- `EditTitle`
- `ValidationError`
- `RootIdea`
- `BranchIdea`

### `ContinuityPanel`

**Content**

- Three `ContinuityField` controls: Last worked on, Last decision, Next step

**Properties**

- Fields
- Current edit field
- Save state

**Visual states**

- `Complete`
- `MissingSomeContext`
- `Empty`
- `Editing`
- `SaveFailed`

### `ContinuityField`

**Properties**

- `Label`
- `Text`
- `Placeholder`
- `IsEditing`
- `IsRequiredForCompletion` only if product policy later uses it
- `HasValidationError`

**Commands**

- Begin edit
- Update draft
- Commit
- Cancel

**Rules**

- Empty is generally valid.
- Multi-line fields expand within a sensible maximum and then scroll.
- Escape restores the last committed value only while editing.

### `IdeaSectionSwitcher`

Sections:

- Overview
- History
- Lineage
- References

Expose as tabs with correct selected semantics.

### `IdeaHistoryList`

**Inputs**

- Paged events
- Selected/highlighted event ID
- Loading state

**Commands**

- Load more
- Open related idea/reference
- Edit event detail only if product explicitly supports it

### `IdeaLineagePanel`

**Content**

- Project root
- Parent
- Children/branches
- Combine links
- Active path summary
- Open Project Map action

Provide all map actions in non-spatial form.

### `ReferenceList` and `ReferenceCard`

`ReferenceCard` properties:

- Type
- Display name
- Host/path metadata
- Availability
- Thumbnail if available
- IsManaged

Commands:

- Open
- Reveal
- Relocate
- Retry copy
- Remove link
- Delete managed attachment with explicit confirmation

Visual states:

- `Available`
- `Loading`
- `Missing`
- `UnsupportedPreview`
- `OpenFailed`
- `Copying`
- `CopyFailed`

## 7. Map components

### `ProjectMapView`

**Responsibility**

- Hosts project selector, toolbar, graph surface, equivalent lineage list, and map states.

**Inputs**

- Graph projection
- Layout result
- Selected idea
- Viewport state
- Busy/error state

**Commands**

- Select project
- Select/open idea
- Fit
- Zoom
- Pan/center
- Branch/combine actions
- Retry layout
- Switch to lineage list

**Visual states**

- `AllProjects`
- `SingleProject`
- `NoProjects`
- `RootOnly`
- `GraphReady`
- `LayoutPending`
- `LayoutFailed`
- `LineageListMode`

### `MapSurface`

A composition of:

- `MapEdgeCanvas`
- XAML node host
- Selection/focus overlay
- Optional mini legend

It should not be one monolithic custom drawing control.

### `MapEdgeCanvas`

Custom `SKCanvasElement`.

**Inputs**

- Immutable edge geometry collection
- Selected path IDs
- Hovered relation ID if hit testing is enabled
- Theme-resolved paint descriptors
- Animation progress where allowed

**Responsibilities**

- Render branch and combine paths
- Render arrowheads/markers
- Render selected path emphasis
- Optional relation hit testing

**Not responsible for**

- Domain queries
- Node layout calculation
- Focus navigation
- Text labels that require accessibility

### `IdeaMapNode`

**Properties**

- Idea ID/title
- Stage
- Direction
- Attention
- Project accent
- Is root
- Is selected
- Is on active path
- Child count

**Commands**

- Select/open
- Branch
- Set direction
- Show context menu

**Visual states**

- `Root`
- `ActiveBranch`
- `CandidateBranch`
- `RejectedBranch`
- `Paused`
- `Completed`
- `Selected`
- `KeyboardFocused`

Selection and focus groups must combine rather than overwrite each other.

### `MapViewportToolbar`

Controls:

- Fit project/all
- Zoom out
- Zoom percentage
- Zoom in
- Center selected
- Reset rotation is unnecessary because rotation is not supported

### `MapLegend`

- Branch
- Candidate
- Rejected
- Combined into
- Active path

Keep collapsed by default if treatments are self-explanatory, but always accessible.

## 8. Timeline components

### `ProjectTimelineView`

**Inputs**

- Project context
- Event filters
- Event groups
- Loading/paging state
- Highlighted event

**Commands**

- Select project
- Toggle event type
- Change sort
- Load more
- Open event idea

**Visual states**

- `AllProjects`
- `SingleProject`
- `HasEvents`
- `Empty`
- `FilteredEmpty`
- `LoadingInitial`
- `LoadingMore`
- `Error`

### `TimelineDateGroup`

- Absolute date heading
- Optional relative label
- Events collection

### `TimelineEventItem`

**Properties**

- Event kind
- Timestamp
- Idea title
- Branch path
- Event title/detail
- Old/new stage
- Related idea IDs
- IsHighlighted

**Visual states**

- `Capture`
- `Progress`
- `Decision`
- `StageChange`
- `Pause`
- `Resume`
- `Branch`
- `DirectionChange`
- `Combine`
- `Complete`
- `Reference`
- `Archive`
- `Highlighted`

## 9. Dialog and overlay components

### `QuickCaptureDialogContent`

Fields:

- Title
- Optional seed note
- Optional advanced relation settings

States:

- `Ready`
- `Submitting`
- `ValidationError`
- `SaveFailed`
- `Succeeded`

### `BranchComposerDialogContent`

Fields:

- Source summary
- Branch title
- Intent/hypothesis
- Inheritance checkboxes
- Candidate/Active selection

States:

- `Ready`
- `Submitting`
- `ValidationError`
- `CycleOrPolicyError`
- `SaveFailed`

### `CombineIdeasDialogContent`

Fields:

- Source
- Destination selector restricted by policy
- Rationale
- Reference-copy options
- Non-destructive explanation

States:

- `Ready`
- `InvalidDestination`
- `DuplicateRelation`
- `Submitting`
- `SaveFailed`
- `Succeeded`

### `DecisionComposer`

- Decision title/summary
- Rationale
- Alternatives considered, optional
- Affects intended outcome toggle, optional
- Record action

### `ProgressComposer`

- What changed
- What was learned
- Optional new next step
- Record action

### `ConfirmationDialogContent`

Use for destructive or lineage-impacting actions only. Do not confirm routine moves or edits.

## 10. Global feedback components

### `SaveStatusIndicator`

States:

- `Idle`
- `Dirty`
- `Saving`
- `SavedRecently`
- `Failed`
- `Conflict`

Must include text or accessible name, not spinner alone.

### `UndoToast`

Properties:

- Message
- Expiry
- Undo availability
- Operation ID

Commands:

- Undo
- Dismiss

Pause expiry while pointer is over the toast or keyboard focus is within it.

### `GlobalErrorBar`

Use for persistence, migration, read-only, or recovery failures that affect broad operation.

Actions:

- Retry
- Open recovery
- Export diagnostics
- Dismiss only when safe

### `CommandPalette`

- Search box
- Results grouped by Ideas, Projects, Commands
- Keyboard selection
- Empty/no-results state

### `RecoveryCenterPage`

- Recovery drafts
- Failed operations
- Backup/restore
- Database status
- Missing managed attachments
- Diagnostics export

### `SettingsPage`

Initial settings:

- Theme: System, Light, Dark
- Dormancy threshold
- Reduced motion: System/default plus explicit override if supported
- Default managed-vs-external attachment behavior
- Backup retention
- Startup restoration behavior
- Diagnostics level

## 11. Shared primitives

Use existing accessible controls before creating custom ones:

- `Button`
- `TextBox`
- `AutoSuggestBox` where appropriate
- `ComboBox`
- `ListView`/`ItemsRepeater`
- `MenuFlyout`
- `ContentDialog`
- `TeachingTip` sparingly
- `InfoBar` for actionable errors
- `ProgressRing` with text
- `ScrollViewer`

Custom shared primitives may include:

- `StateChip`
- `ProjectAccentMarker`
- `BranchPathLabel`
- `EmptyState`
- `InlineEditableText`
- `SectionHeader`
- `KeyboardShortcutHint`

## 12. Visual-state implementation rules

- Define orthogonal state groups so focus, selection, attention, and direction can coexist.
- Do not encode domain state by setting `IsEnabled=false`; paused, completed, and rejected ideas remain interactive.
- Use `VisualStateManager` and theme resources instead of code-behind color changes.
- Keep animations optional and tokenized.
- Ensure state transitions leave a valid resting state when animation is disabled.
- Add automation properties in the control template or binding layer.

## 13. Component ownership rules

- Views own visual composition and local mechanics.
- Feature models own presentation state and inputs.
- Application handlers own use-case orchestration.
- Domain policies own validity.
- Repositories own atomic persistence.
- No component decides whether a lifecycle transition is valid by itself.
- No map control determines project membership.
- No dialog creates history text independently of the event factory.

## 14. Debugging and test hooks

Every major control should support stable automation identification through attached automation IDs or names derived from stable IDs, not visible titles alone.

Examples:

```text
IdeaCard_{ideaId}
StageLane_{stage}
MapNode_{ideaId}
TimelineEvent_{eventId}
ProjectPicker
QuickCapture_Title
Focus_NextStep
```

Expose debug overlays only in development builds:

- Layout bounds
- Focus order
- Automation names
- Map node coordinates and edge routing
- Current revisions/save state
- Rendered item counts

## 15. Component-completion checklist

A component is ready when:

- Its responsibility is singular and documented.
- It works with light, dark, and high contrast resources.
- It supports text scaling.
- Keyboard focus is visible.
- Pointer, keyboard, and screen-reader paths exist.
- Rest, hover, pressed, focus, selected, disabled where legitimate, loading, empty, and error states are considered.
- Motion respects reduced-motion preference.
- It has design-gallery fixtures for relevant states.
- It does not directly access storage or global singletons.
- It has stable automation identifiers where UI testing needs them.
