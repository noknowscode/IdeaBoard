using IdeaBoard.Domain;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;

namespace IdeaBoard.App.Presentation;

public sealed partial class StageBoardView : UserControl
{
    private MainPage? _shell;

    public StageBoardView()
    {
        this.InitializeComponent();
    }

    public void Attach(MainPage shell) => _shell = shell;

    private static BoardCard? CardOf(object sender) => (sender as FrameworkElement)?.DataContext as BoardCard;

    private static BoardLane? LaneOf(object sender) => (sender as FrameworkElement)?.DataContext as BoardLane;

    private void OnCardClick(object sender, RoutedEventArgs e)
    {
        if (CardOf(sender) is { } card)
        {
            _shell?.OpenIdea(card.Id);
        }
    }

    private void OnCardRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (CardOf(sender) is { } card && _shell is { } shell)
        {
            var stage = Enum.Parse<IdeaStage>(card.StageLabel);
            shell.BuildIdeaMenu(card.Id, card.Title, stage, card.DirectionLabel, card.IsRoot)
                .ShowAt((FrameworkElement)sender, e.GetPosition((UIElement)sender));
            e.Handled = true;
        }
    }

    // Drag is an input adapter for the same MoveIdeaToStage command the menu uses (arch brief §9).

    private void OnCardDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (CardOf(sender) is { } card)
        {
            args.Data.SetText(card.Id.ToString("N"));
            args.Data.RequestedOperation = DataPackageOperation.Move;
        }
    }

    private void OnLaneDragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Move;
        if (LaneOf(sender) is { } lane)
        {
            e.DragUIOverride.Caption = $"Move to {lane.Title}";
        }
    }

    private async void OnLaneDrop(object sender, DragEventArgs e)
    {
        if (LaneOf(sender) is not { } lane || _shell?.Model is not { } model)
        {
            return;
        }
        try
        {
            var text = await e.DataView.GetTextAsync();
            var id = Guid.ParseExact(text, "N");
            await _shell.RunGuardedAsync(async () => await model.MoveStageAsync(id, lane.Stage), "Stage change failed");
        }
        catch
        {
            // Invalid drop payload: ignore.
        }
    }

    private void OnEmptyCaptureClick(object sender, RoutedEventArgs e) =>
        _ = _shell?.ShowCaptureDialogAsync();

    private void OnResetFiltersClick(object sender, RoutedEventArgs e)
    {
        _shell?.Model?.ResetFilters();
        _shell?.SyncFilterVisuals();
    }
}
