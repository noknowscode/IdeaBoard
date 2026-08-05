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
    private bool _fitPending;

    public ProjectMapView()
    {
        this.InitializeComponent();
        // The viewport is 0 on first render, so neither the grid nor the auto-fit can be
        // sized until layout settles. Both are retried as the surface takes its real size.
        MapScroller.SizeChanged += (_, _) =>
        {
            if (_snapshot is { } snapshot)
            {
                Render(snapshot);
                TryAutoFit();
            }
        };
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

        // Extend the drawing surface past the content so the grid still fills the viewport
        // when a project is small; fit and zoom continue to measure the content, not this.
        var surfaceWidth = Math.Max(snapshot.Width, MapScroller.ViewportWidth / _zoom + 240);
        var surfaceHeight = Math.Max(snapshot.Height, MapScroller.ViewportHeight / _zoom + 240);
        MapCanvas.Width = surfaceWidth;
        MapCanvas.Height = surfaceHeight;
        ApplyZoom();

        // Drafting-paper grid, added first so everything else sits on top of it.
        foreach (var line in BuildGrid(surfaceWidth, surfaceHeight))
        {
            MapCanvas.Children.Add(line);
        }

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

        // Connector endpoints: a hollow ring where a path arrives, a filled dot where one leaves.
        var endpointStroke = Token("IdeaBoard.BorderStrong.Brush");
        foreach (var edge in snapshot.Edges)
        {
            MapCanvas.Children.Add(Endpoint(edge.X1, edge.Y1, filled: true, endpointStroke));
            MapCanvas.Children.Add(Endpoint(edge.X2, edge.Y2, filled: false, endpointStroke));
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
            _fitPending = true;
            DispatcherQueue.TryEnqueue(TryAutoFit);
        }
    }

    /// <summary>
    /// Fits only once the surface has a believable size. Fitting against a half-measured viewport
    /// is what produced a map zoomed to 56% for a graph that comfortably fits at 100%.
    /// </summary>
    private void TryAutoFit()
    {
        if (!_fitPending || MapScroller.ViewportWidth < 200 || MapScroller.ViewportHeight < 200)
        {
            return;
        }
        _fitPending = false;
        OnFitClick(this, new RoutedEventArgs());
    }

    private const double MinorGrid = 26;
    private const double MajorEvery = 4;

    /// <summary>
    /// A two-tier hairline grid built as two Path geometries — one element per tier regardless of
    /// how many lines it contains, rather than thousands of Rectangles on the canvas.
    /// </summary>
    private static IEnumerable<Microsoft.UI.Xaml.Shapes.Path> BuildGrid(double width, double height)
    {
        var minor = new PathGeometry();
        var major = new PathGeometry();

        void AddLine(PathGeometry into, double x1, double y1, double x2, double y2) =>
            into.Figures.Add(new PathFigure
            {
                StartPoint = new Windows.Foundation.Point(x1, y1),
                Segments = { new LineSegment { Point = new Windows.Foundation.Point(x2, y2) } },
            });

        var column = 0;
        for (var x = 0d; x <= width; x += MinorGrid, column++)
        {
            AddLine(column % MajorEvery == 0 ? major : minor, x, 0, x, height);
        }
        var row = 0;
        for (var y = 0d; y <= height; y += MinorGrid, row++)
        {
            AddLine(row % MajorEvery == 0 ? major : minor, 0, y, width, y);
        }

        yield return new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = minor,
            Stroke = Token("IdeaBoard.Border.Brush"),
            StrokeThickness = 1,
            Opacity = 0.45,
            IsHitTestVisible = false,
        };
        yield return new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = major,
            Stroke = Token("IdeaBoard.Border.Brush"),
            StrokeThickness = 1,
            Opacity = 0.9,
            IsHitTestVisible = false,
        };
    }

    private static Microsoft.UI.Xaml.Media.Brush Token(string key) =>
        (Microsoft.UI.Xaml.Media.Brush)XamlApplication.Current.Resources[key];

    private static Ellipse Endpoint(double x, double y, bool filled, Microsoft.UI.Xaml.Media.Brush stroke)
    {
        const double size = 7;
        var dot = new Ellipse
        {
            Width = size,
            Height = size,
            Stroke = stroke,
            StrokeThickness = 1.4,
            Fill = filled ? stroke : Token("IdeaBoard.Surface.Brush"),
        };
        Canvas.SetLeft(dot, x - size / 2);
        Canvas.SetTop(dot, y - size / 2);
        return dot;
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
        var stack = new StackPanel { Spacing = 6 };

        // Stage eyebrow left, project-family dot right — same language as a board card.
        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
        };
        header.Children.Add(WithColumn(new TextBlock
        {
            Text = node.StageEyebrow,
            Style = (Style)XamlApplication.Current.Resources["IdeaBoard.Eyebrow"],
            VerticalAlignment = VerticalAlignment.Center,
        }, 0));
        header.Children.Add(WithColumn(new Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = accent,
            VerticalAlignment = VerticalAlignment.Center,
        }, 1));
        stack.Children.Add(header);
        stack.Children.Add(new TextBlock
        {
            Text = node.Title,
            Style = (Style)XamlApplication.Current.Resources["IdeaBoard.CardTitle"],
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (node.HasSummary)
        {
            stack.Children.Add(new TextBlock
            {
                Text = node.Summary,
                Style = (Style)XamlApplication.Current.Resources["IdeaBoard.Body"],
                MaxLines = 3,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }
        stack.Children.Add(new Border
        {
            Background = Token("IdeaBoard.SurfaceSubtle.Brush"),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 2, 0, 0),
            Child = new TextBlock
            {
                Text = node.StandingChip,
                Style = (Style)XamlApplication.Current.Resources["IdeaBoard.Meta"],
                Foreground = Token("IdeaBoard.InkSecondary.Brush"),
            },
        });

        var content = new Border
        {
            Width = node.Width,
            Height = node.Height,
            Background = Token("IdeaBoard.Surface.Brush"),
            // Every node keeps the same hairline; the accent edge and left-most position identify the root.
            BorderBrush = Token("IdeaBoard.Border.Brush"),
            BorderThickness = new Thickness(1),
            CornerRadius = (CornerRadius)XamlApplication.Current.Resources["IdeaBoard.RadiusLarge"],
            // Rejected directions recede but stay legible — never disabled-looking.
            Opacity = node.Direction == DirectionState.Rejected ? 0.6 : 1,
            Child = new Border { Padding = new Thickness(15, 12, 15, 12), Child = stack },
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
