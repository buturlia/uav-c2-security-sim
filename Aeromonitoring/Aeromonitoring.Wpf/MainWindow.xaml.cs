using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public partial class MainWindow : Window
{
    private static readonly Brush GridBrush = CreateBrush(20, 36, 54);
    private static readonly Brush GridTextBrush = CreateBrush(65, 91, 117);
    private static readonly Brush RouteBrush = CreateBrush(57, 84, 112);
    private static readonly Brush AccentBrush = CreateBrush(76, 194, 255);
    private static readonly Brush TextBrush = CreateBrush(234, 243, 255);
    private static readonly Brush MutedBrush = CreateBrush(143, 166, 192);
    private static readonly Brush BaseBrush = CreateBrush(84, 214, 139);
    private static readonly Brush ZoneFillBrush = CreateBrush(59, 255, 107, 107);
    private static readonly Brush ZoneStrokeBrush = CreateBrush(255, 107, 107);
    private static readonly Brush WarningBrush = CreateBrush(255, 200, 87);
    private static readonly Brush DangerBrush = CreateBrush(255, 107, 107);
    private static readonly Brush FlyingBrush = CreateBrush(76, 194, 255);
    private static readonly Brush ReturningBrush = CreateBrush(255, 200, 87);
    private static readonly Brush ChargingBrush = CreateBrush(121, 224, 232);
    private static readonly Brush SurfaceBrush = CreateBrush(9, 19, 33);

    private readonly MainViewModel viewModel;
    private bool disposed;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();

        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = viewModel;

        viewModel.MapInvalidated += OnMapInvalidated;
        viewModel.NewMissionRequested += OnNewMissionRequested;
        viewModel.EditMissionRequested += OnEditMissionRequested;
        viewModel.DeleteMissionRequested += OnDeleteMissionRequested;
        Loaded += (_, _) => DrawMap();
        Closed += (_, _) => DisposeViewModel();
    }

    public void DisposeViewModel()
    {
        if (disposed)
            return;

        disposed = true;
        viewModel.MapInvalidated -= OnMapInvalidated;
        viewModel.NewMissionRequested -= OnNewMissionRequested;
        viewModel.EditMissionRequested -= OnEditMissionRequested;
        viewModel.DeleteMissionRequested -= OnDeleteMissionRequested;
        viewModel.Dispose();
    }

    private void OnMapInvalidated(object? sender, EventArgs e)
    {
        if (IsLoaded && !disposed)
            DrawMap();
    }

    private void OnNewMissionRequested(object? sender, EventArgs e)
    {
        OpenMissionEditor(null);
    }

    private void OnEditMissionRequested(object? sender, EventArgs e)
    {
        Mission? mission = viewModel.SelectedMission?.Mission;

        if (mission is not null)
            OpenMissionEditor(mission);
    }

    private void OnDeleteMissionRequested(object? sender, EventArgs e)
    {
        MissionItemViewModel? selected = viewModel.SelectedMission;

        if (selected is null)
            return;

        MessageBoxResult answer = MessageBox.Show(
            this,
            $"Удалить задание «{selected.Name}»?",
            "Удаление задания",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer == MessageBoxResult.Yes)
            viewModel.DeleteSelectedMission();
    }

    private void OpenMissionEditor(Mission? mission)
    {
        MissionEditorViewModel editorViewModel = viewModel.CreateMissionEditorViewModel(mission);
        var editor = new MissionEditorWindow(editorViewModel) { Owner = this };

        if (editor.ShowDialog() == true && !string.IsNullOrWhiteSpace(editorViewModel.SavedMissionName))
        {
            viewModel.ReloadMissions(editorViewModel.SavedMissionName);
            viewModel.ReportMissionSaved(editorViewModel.SavedMissionName);
        }
    }

    private void MapCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (IsLoaded && !disposed)
            DrawMap();
    }

    private void DrawMap()
    {
        if (MapCanvas is null)
            return;

        MapCanvas.Children.Clear();

        double width = MapCanvas.ActualWidth;
        double height = MapCanvas.ActualHeight;

        if (width < 80 || height < 80)
            return;

        MapBounds bounds = CalculateBounds();

        double worldWidth = bounds.MaxX - bounds.MinX;
        double worldHeight = bounds.MaxY - bounds.MinY;

        if (worldWidth <= 0 || worldHeight <= 0)
            return;

        double scale = Math.Min((width - 28) / worldWidth, (height - 28) / worldHeight);

        if (scale <= 0)
            return;

        double originX = (width - worldWidth * scale) / 2 - bounds.MinX * scale;
        double originY = (height - worldHeight * scale) / 2 + bounds.MaxY * scale;

        Point Project(double x, double y)
        {
            return new Point(originX + x * scale, originY - y * scale);
        }

        DrawGrid(Project, bounds, height);
        DrawZones(Project, scale);
        DrawRoutes(Project);
        DrawBase(Project);
        DrawDrones(Project, width);
        DrawScaleBar(width, height, scale);
    }

    private MapBounds CalculateBounds()
    {
        double minX = -70;
        double maxX = 330;
        double minY = -90;
        double maxY = 220;

        foreach (GeoZone zone in viewModel.ForbiddenZones)
        {
            minX = Math.Min(minX, zone.CenterX - zone.Radius);
            maxX = Math.Max(maxX, zone.CenterX + zone.Radius);
            minY = Math.Min(minY, zone.CenterY - zone.Radius);
            maxY = Math.Max(maxY, zone.CenterY + zone.Radius);
        }

        foreach (MissionItemViewModel mission in viewModel.Missions)
        {
            foreach (RoutePoint point in mission.Mission.Points)
            {
                minX = Math.Min(minX, point.X);
                maxX = Math.Max(maxX, point.X);
                minY = Math.Min(minY, point.Y);
                maxY = Math.Max(maxY, point.Y);
            }
        }

        foreach (DroneItemViewModel drone in viewModel.Drones)
        {
            minX = Math.Min(minX, drone.Drone.Position.X);
            maxX = Math.Max(maxX, drone.Drone.Position.X);
            minY = Math.Min(minY, drone.Drone.Position.Y);
            maxY = Math.Max(maxY, drone.Drone.Position.Y);
        }

        return new MapBounds(minX - 25, maxX + 25, minY - 25, maxY + 25);
    }

    private void DrawGrid(
        Func<double, double, Point> project,
        MapBounds bounds,
        double height)
    {
        const double step = 50;

        double startX = Math.Ceiling(bounds.MinX / step) * step;

        for (double x = startX; x <= bounds.MaxX; x += step)
        {
            Point top = project(x, bounds.MaxY);
            Point bottom = project(x, bounds.MinY);

            MapCanvas.Children.Add(new Line
            {
                X1 = top.X,
                Y1 = top.Y,
                X2 = bottom.X,
                Y2 = bottom.Y,
                Stroke = GridBrush,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            });

            if (Math.Abs(x % 100) < 0.01)
            {
                var label = new TextBlock
                {
                    Text = $"{x:F0}",
                    FontSize = 9,
                    Foreground = GridTextBrush
                };

                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(label, top.X + 3);
                Canvas.SetTop(label, height - 16);
                MapCanvas.Children.Add(label);
            }
        }

        double startY = Math.Ceiling(bounds.MinY / step) * step;

        for (double y = startY; y <= bounds.MaxY; y += step)
        {
            Point left = project(bounds.MinX, y);
            Point right = project(bounds.MaxX, y);

            MapCanvas.Children.Add(new Line
            {
                X1 = left.X,
                Y1 = left.Y,
                X2 = right.X,
                Y2 = right.Y,
                Stroke = GridBrush,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            });

            if (Math.Abs(y % 100) < 0.01)
            {
                var label = new TextBlock
                {
                    Text = $"{y:F0}",
                    FontSize = 9,
                    Foreground = GridTextBrush
                };

                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(label, 5);
                Canvas.SetTop(label, left.Y - label.DesiredSize.Height - 2);
                MapCanvas.Children.Add(label);
            }
        }
    }

    private void DrawZones(Func<double, double, Point> project, double scale)
    {
        foreach (GeoZone zone in viewModel.ForbiddenZones)
        {
            Point center = project(zone.CenterX, zone.CenterY);
            double radius = zone.Radius * scale;

            var circle = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Fill = ZoneFillBrush,
                Stroke = ZoneStrokeBrush,
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 4, 3 }
            };

            Canvas.SetLeft(circle, center.X - radius);
            Canvas.SetTop(circle, center.Y - radius);
            MapCanvas.Children.Add(circle);

            var label = new TextBlock
            {
                Text = zone.Name,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DangerBrush
            };

            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, center.X - label.DesiredSize.Width / 2);
            Canvas.SetTop(label, center.Y + radius - label.DesiredSize.Height - 5);
            MapCanvas.Children.Add(label);
        }
    }

    private void DrawRoutes(Func<double, double, Point> project)
    {
        IEnumerable<MissionItemViewModel> ordered = viewModel.Missions
            .OrderBy(mission => ReferenceEquals(mission, viewModel.SelectedMission) ? 1 : 0);

        foreach (MissionItemViewModel mission in ordered)
        {
            bool selected = ReferenceEquals(mission, viewModel.SelectedMission);
            var points = new PointCollection { project(0, 0) };

            foreach (RoutePoint point in mission.Mission.Points)
                points.Add(project(point.X, point.Y));

            points.Add(project(0, 0));

            MapCanvas.Children.Add(new Polyline
            {
                Points = points,
                Stroke = selected ? AccentBrush : RouteBrush,
                StrokeThickness = selected ? 2.6 : 1.4,
                StrokeDashArray = selected ? null : new DoubleCollection { 4, 5 },
                StrokeLineJoin = PenLineJoin.Round,
                Opacity = selected ? 1 : 0.55
            });

            if (!selected)
                continue;

            int index = 1;

            foreach (RoutePoint point in mission.Mission.Points)
            {
                Point screen = project(point.X, point.Y);
                var dot = new Ellipse
                {
                    Width = 12,
                    Height = 12,
                    Fill = SurfaceBrush,
                    Stroke = AccentBrush,
                    StrokeThickness = 2
                };

                Canvas.SetLeft(dot, screen.X - 6);
                Canvas.SetTop(dot, screen.Y - 6);
                MapCanvas.Children.Add(dot);

                var number = new TextBlock
                {
                    Text = index.ToString(),
                    FontSize = 8,
                    FontWeight = FontWeights.Bold,
                    Foreground = TextBrush
                };

                number.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(number, screen.X - number.DesiredSize.Width / 2);
                Canvas.SetTop(number, screen.Y - number.DesiredSize.Height / 2);
                MapCanvas.Children.Add(number);

                index++;
            }
        }
    }

    private void DrawBase(Func<double, double, Point> project)
    {
        Point point = project(0, 0);

        var circle = new Ellipse
        {
            Width = 17,
            Height = 17,
            Fill = BaseBrush,
            Stroke = TextBrush,
            StrokeThickness = 1.5
        };

        Canvas.SetLeft(circle, point.X - 8.5);
        Canvas.SetTop(circle, point.Y - 8.5);
        MapCanvas.Children.Add(circle);

        var label = new TextBlock
        {
            Text = "БАЗА",
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = BaseBrush
        };

        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(label, point.X - label.DesiredSize.Width / 2);
        Canvas.SetTop(label, point.Y + 12);
        MapCanvas.Children.Add(label);
    }

    private void DrawDrones(
        Func<double, double, Point> project,
        double width)
    {
        int baseCount = viewModel.Drones.Count(item => item.Drone.State == DroneState.OnBase);
        int baseIndex = 0;

        foreach (DroneItemViewModel item in viewModel.Drones)
        {
            Drone drone = item.Drone;
            Point point = project(drone.Position.X, drone.Position.Y);

            if (drone.State == DroneState.OnBase && baseCount > 0)
            {
                double shiftY = (baseIndex - (baseCount - 1) / 2.0) * 21;
                point = new Point(point.X + 26, point.Y + shiftY);
                baseIndex++;
            }

            bool selected = ReferenceEquals(item, viewModel.SelectedDrone);

            if (selected)
            {
                var glow = new Ellipse
                {
                    Width = 34,
                    Height = 34,
                    Fill = Brushes.Transparent,
                    Stroke = AccentBrush,
                    StrokeThickness = 1.5,
                    Opacity = 0.65
                };

                Canvas.SetLeft(glow, point.X - 17);
                Canvas.SetTop(glow, point.Y - 17);
                MapCanvas.Children.Add(glow);
            }

            if (drone.Channel != ChannelState.Normal)
            {
                double ringSize = drone.Channel == ChannelState.Lost ? 30 : 26;

                var ring = new Ellipse
                {
                    Width = ringSize,
                    Height = ringSize,
                    Fill = Brushes.Transparent,
                    Stroke = drone.Channel == ChannelState.Lost ? DangerBrush : WarningBrush,
                    StrokeThickness = 1.5,
                    StrokeDashArray = new DoubleCollection { 2, 2 }
                };

                Canvas.SetLeft(ring, point.X - ringSize / 2);
                Canvas.SetTop(ring, point.Y - ringSize / 2);
                MapCanvas.Children.Add(ring);
            }

            var marker = new Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = GetStateBrush(drone.State),
                Stroke = TextBrush,
                StrokeThickness = 1.5
            };

            Canvas.SetLeft(marker, point.X - 9);
            Canvas.SetTop(marker, point.Y - 9);
            MapCanvas.Children.Add(marker);

            var label = new TextBlock
            {
                Text = $"{drone.Name} · {drone.Battery}%",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextBrush
            };

            if (!selected && drone.State == DroneState.OnBase)
                continue;

            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double labelLeft = point.X + 14;

            if (labelLeft + label.DesiredSize.Width > width - 8)
                labelLeft = point.X - 14 - label.DesiredSize.Width;

            Canvas.SetLeft(label, labelLeft);
            Canvas.SetTop(label, point.Y - label.DesiredSize.Height / 2);
            MapCanvas.Children.Add(label);
        }
    }

    private void DrawScaleBar(double width, double height, double scale)
    {
        const double meters = 50;
        double pixels = meters * scale;

        double right = width - 20;
        double left = right - pixels;
        double y = height - 20;

        MapCanvas.Children.Add(new Line
        {
            X1 = left,
            Y1 = y,
            X2 = right,
            Y2 = y,
            Stroke = MutedBrush,
            StrokeThickness = 2
        });

        MapCanvas.Children.Add(new Line
        {
            X1 = left,
            Y1 = y - 5,
            X2 = left,
            Y2 = y + 5,
            Stroke = MutedBrush,
            StrokeThickness = 2
        });

        MapCanvas.Children.Add(new Line
        {
            X1 = right,
            Y1 = y - 5,
            X2 = right,
            Y2 = y + 5,
            Stroke = MutedBrush,
            StrokeThickness = 2
        });

        var label = new TextBlock
        {
            Text = $"{meters:F0} м",
            FontSize = 9,
            Foreground = MutedBrush
        };

        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(label, left + (pixels - label.DesiredSize.Width) / 2);
        Canvas.SetTop(label, y - label.DesiredSize.Height - 7);
        MapCanvas.Children.Add(label);
    }

    private static Brush GetStateBrush(DroneState state)
    {
        return state switch
        {
            DroneState.OnBase => BaseBrush,
            DroneState.Flying => FlyingBrush,
            DroneState.Returning => ReturningBrush,
            DroneState.Charging => ChargingBrush,
            DroneState.Failed => DangerBrush,
            _ => MutedBrush
        };
    }

    private static SolidColorBrush CreateBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush CreateBrush(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private readonly record struct MapBounds(
        double MinX,
        double MaxX,
        double MinY,
        double MaxY);
}
