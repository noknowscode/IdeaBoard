using IdeaBoard.Domain;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace IdeaBoard.App.Presentation;

/// <summary>
/// Project map. Nodes stay XAML controls (focusable, accessible); edges are rendered as Path
/// geometries built from the deterministic GraphLayoutService result. The viewport (zoom/scroll)
/// is view-owned transient state, per arch brief §11.
/// </summary>
public sealed partial class ProjectMapView : UserControl
{
    private const double MinZoom = 0.5;
    private const double MaxZoom = 1.8;

    private MainPage? _shell;
    private bool _listening;
    private double _zoom = 1.0;
    private MapSnapshot? _snapshot;
    private readonly Dictionary<Guid, Button> _nodeButtons = [];
    private string? _lastContext;

    public ProjectMapView()
    {
        this.InitializeComponent();
    }

    public void Attach(MainPage shell)
    {
        _shell = shell;
        if (!_listening)
        {
            _listening = true;
            _ = ListenAsync();
        }
    }

    private async Task ListenAsync()
    {
        if (_shell?.Model is not { } model)
        {
            return;
        }
        try
        {
            await foreach (var _ in model.Refresh.Listen())
            {
                var snapshot = await model.Projections.BuildMapAsync(model.SelectedProjectRootId, CancellationToken.None);
                Render(snapshot);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Render(MapSnapshot snapshot)
    {
        _snapshot = snapshot;
        ContextLabel.Text = snapshot.ContextLabel;
        LineageList.ItemsSource = snapshot.LineageList;
        EmptyState.Visibility = snapshot.HasProjects ? Visibility.Collapsed : Visibility.Visible;

        MapCanvas.Children.Clear();
        MapCanvas.Width = snapshot.Width;
        MapCanvas.Height = snapshot.Height;
        ApplyZoom();

        var border = (Brush)XamlApplication.Current.Resources["IdeaBoard.BorderStrong.Brush"];
        var combineBrush = (Brush)XamlApplication.Current.Resources["IdeaBoard.InkMuted.Brush"];

        // Edge treatments (design brief §13): branch solid, combine dashed cross-link, rejected dashed + faded.
        foreach (var edge in snapshot.Edges)
        {
            var midX = (edge.X1 + edge.X2) / 2;
            var geometry = new PathGeometry
            {
                Figures =
                {
                    new PathFigure
                    {
                        StartPoint = new Windows.Foundation.Point(edge.X1, edge.Y1),
                        Segments =
                        {
                            new BezierSegment
                            {
                                Point1 = new Windows.Foundation.Point(midX, edge.Y1),
                                Point2 = new Windows.Foundation.Point(midX, edge.Y2),
                                Point3 = new Windows.Foundation.Point(edge.X2, edge.Y2),
                            },
                        },
                    },
                },
            };
            var path = new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = geometry,
                Stroke = edge.IsCombine ? combineBrush : border,
                StrokeThickness = edge.IsCombine ? 1.5 : 2,
                Opacity = edge.IsToRejected ? 0.45 : 1,
            };
            if (edge.IsCombine || edge.IsToRejected)
            {
                path.StrokeDashArray = [4, 4];
            }
            MapCanvas.Children.Add(path);
        }

        _nodeButtons.Clear();
        foreach (var node in snapshot.Nodes)
        {
            var button = BuildNode(node);
            _nodeButtons[node.Id] = button;
            MapCanvas.Children.Add(button);
        }

        // Changing project scope refits the viewport (interaction brief §17.4).
        if (snapshot.ContextLabel != _lastContext)
        {
            _lastContext = snapshot.ContextLabel;
            DispatcherQueue.TryEnqueue(() => OnFitClick(this, new RoutedEventArgs()));
        }
    }

    /// <summary>Keyboard traversal (interaction brief §17.3): Left parent, Right first child, Up/Down siblings, Home root.</summary>
    private void OnNodeKeyDown(MapNodeItem node, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (_snapshot is not { } snapshot)
        {
            return;
        }
        var siblings = snapshot.Nodes
            .Where(n => n.ParentId == node.ParentId && (node.ParentId != Guid.Empty || n.IsRoot))
            .OrderBy(n => n.Y)
            .ToList();
        var index = siblings.FindIndex(n => n.Id == node.Id);

        Guid? target = e.Key switch
        {
            Windows.System.VirtualKey.Left when node.ParentId != Guid.Empty => node.ParentId,
            Windows.System.VirtualKey.Right =>
                snapshot.Nodes.Where(n => n.ParentId == node.Id).OrderBy(n => n.Y).FirstOrDefault()?.Id,
            Windows.System.VirtualKey.Up when index > 0 => siblings[index - 1].Id,
            Windows.System.VirtualKey.Down when index >= 0 && index < siblings.Count - 1 => siblings[index + 1].Id,
            Windows.System.VirtualKey.Home => RootOf(snapshot, node).Id,
            _ => null,
        };
        if (target is { } id && _nodeButtons.TryGetValue(id, out var button))
        {
            button.Focus(FocusState.Keyboard);
            e.Handled = true;
        }
    }

    private static MapNodeItem RootOf(MapSnapshot snapshot, MapNodeItem node)
    {
        var current = node;
        while (current.ParentId != Guid.Empty)
        {
            var parent = snapshot.Nodes.FirstOrDefault(n => n.Id == current.ParentId);
            if (parent is null)
            {
                break;
            }
            current = parent;
        }
        return current;
    }

    private Button BuildNode(MapNodeItem node)
    {
        var accent = AccentBrushes.For(node.AccentKey);
        var title = new TextBlock
        {
            Text = node.Title,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            Style = (Style)XamlApplication.Current.Resources["LabelLarge"],
            Foreground = (Brush)XamlApplication.Current.Resources["IdeaBoard.Ink.Brush"],
        };
        var meta = new TextBlock
        {
            Text = node.ShowDirection ? $"{node.StageLabel} · {node.DirectionLabel}" : node.StageLabel,
            Style = (Style)XamlApplication.Current.Resources["LabelSmall"],
            Foreground = (Brush)XamlApplication.Current.Resources["IdeaBoard.InkMuted.Brush"],
        };
        var content = new Border
        {
            Width = node.Width,
            Height = node.Height,
            Background = (Brush)XamlApplication.Current.Resources["IdeaBoard.Surface.Brush"],
            BorderBrush = node.IsRoot ? accent : (Brush)XamlApplication.Current.Resources["IdeaBoard.Border.Brush"],
            BorderThickness = new Thickness(node.IsRoot ? 2 : 1),
            CornerRadius = (CornerRadius)XamlApplication.Current.Resources["IdeaBoard.RadiusLarge"],
            Padding = new Thickness(10, 8, 10, 8),
            Opacity = node.Direction == DirectionState.Rejected ? 0.55 : 1,
            Child = new Grid
            {
                ColumnSpacing = 8,
                ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
                Children =
                {
                    WithColumn(new Border { Width = 3, CornerRadius = new CornerRadius(2), Background = accent }, 0),
                    WithColumn(new StackPanel { Spacing = 4, Children = { title, meta } }, 1),
                },
            },
        };
        var button = new Button
        {
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Content = content,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, node.AccessibleDescription);
        button.Click += (_, _) => _shell?.OpenIdea(node.Id);
        button.KeyDown += (_, e) => OnNodeKeyDown(node, e);
        button.RightTapped += (sender, e) =>
        {
            if (_shell is { } shell)
            {
                var stage = Enum.Parse<IdeaStage>(node.StageLabel);
                shell.BuildIdeaMenu(node.Id, node.Title, stage, node.DirectionLabel, node.IsRoot)
                    .ShowAt((FrameworkElement)sender, e.GetPosition((UIElement)sender));
                e.Handled = true;
            }
        };
        Canvas.SetLeft(button, node.X);
        Canvas.SetTop(button, node.Y);
        return button;
    }

    private static FrameworkElement WithColumn(FrameworkElement element, int column)
    {
        Grid.SetColumn(element, column);
        return element;
    }

    // ----- Viewport -----

    private void ApplyZoom()
    {
        MapScale.ScaleX = _zoom;
        MapScale.ScaleY = _zoom;
        CanvasHost.Width = Math.Max(1, MapCanvas.Width * _zoom);
        CanvasHost.Height = Math.Max(1, MapCanvas.Height * _zoom);
        ZoomLabel.Text = $"{Math.Round(_zoom * 100)}%";
    }

    private void SetZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        ApplyZoom();
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoom + 0.15);

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoom - 0.15);

    private void OnFitClick(object sender, RoutedEventArgs e)
    {
        // Skip when the viewport hasn't been laid out yet; fit never zooms past 100% (legibility over filling).
        if (_snapshot is { Width: > 0, Height: > 0 } && MapScroller.ViewportWidth > 1 && MapScroller.ViewportHeight > 1)
        {
            var scale = Math.Min(1.0, Math.Min(
                MapScroller.ViewportWidth / _snapshot.Width,
                MapScroller.ViewportHeight / _snapshot.Height));
            SetZoom(scale);
            MapScroller.ChangeView(0, 0, null, disableAnimation: true);
        }
    }

    private void OnListToggleClick(object sender, RoutedEventArgs e)
    {
        var show = LineagePanel.Visibility != Visibility.Visible;
        LineagePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        MainPage.SetToggleVisual(ListToggle, show);
    }

    private void OnLineageItemClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is LineageLink link)
        {
            _shell?.OpenIdea(link.Id);
        }
    }
}
