using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MonitorBridge.App.Models;
using MonitorBridge.App.Services;
using MonitorBridge.App.Helpers;
using WpfPoint = System.Windows.Point;
using System.Windows.Shapes;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
namespace MonitorBridge.App;

public partial class MainWindow : Window
{

    private readonly MonitorService _monitorService = new();
    private readonly ScreenCaptureService _captureService = new();
    private readonly InputService _inputService = new();

    private readonly DispatcherTimer _captureTimer;

    private bool _isPreviewRunning;
    private bool _isCapturing;


    
private void PreviewImage_MouseMove(
    object sender,
    WpfMouseEventArgs e)
{
    if (!_isPreviewRunning ||
        MonitorComboBox.SelectedItem is not DisplayMonitor monitor)
        return;

    WpfPoint position = e.GetPosition(PreviewImage);

    bool isInsideImage = CoordinateMapper.TryMapToMonitor(
        position,
        PreviewImage.ActualWidth,
        PreviewImage.ActualHeight,
        monitor.Width,
        monitor.Height,
        out WpfPoint mappedPosition,
        out _
    );

    if (!isInsideImage)
    {
        RemoteCursor.Visibility = Visibility.Collapsed;
        return;
    }

    WpfPoint overlayPosition = e.GetPosition(CursorOverlay);

    RemoteCursor.Visibility = Visibility.Visible;

    Canvas.SetLeft(RemoteCursor, overlayPosition.X);
    Canvas.SetTop(RemoteCursor, overlayPosition.Y);

    StatusText.Text =
        $"Remote cursor | X: {(int)mappedPosition.X} | Y: {(int)mappedPosition.Y}";
}



    public MainWindow()
    {
        InitializeComponent();

        _captureTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };

        _captureTimer.Tick += CaptureTimer_Tick;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshMonitors();
    }


private void RefreshMonitors()
{
    var monitors = _monitorService.GetMonitors();

    MonitorComboBox.ItemsSource = monitors;

    var secondaryMonitor =
        monitors.FirstOrDefault(m => !m.IsPrimary);

    MonitorComboBox.SelectedItem =
        secondaryMonitor ?? monitors.FirstOrDefault();

    var monitorInfo = string.Join(
        " | ",
        monitors.Select(m =>
            $"{m.Name}: X={m.Left}, Y={m.Top}, " +
            $"{m.Width}x{m.Height}")
    );

    StatusText.Text = monitorInfo;
}


    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        StopPreview();
        RefreshMonitors();
    }

    private async void StartStop_Click(object sender, RoutedEventArgs e)
    {
        if (_isPreviewRunning)
        {
            StopPreview();
            return;
        }


        if (MonitorComboBox.SelectedItem is not DisplayMonitor monitor)
        {
            StatusText.Text = "Please select a monitor.";
            return;
        }

        _isPreviewRunning = true;

        StartStopButton.Content = "Stop Preview";
        EmptyState.Visibility = Visibility.Collapsed;
        CursorOverlay.Visibility = Visibility.Visible;

        _captureTimer.Start();

        await CaptureFrameAsync();
    }

    private void StopPreview()
    {
        CursorOverlay.Visibility = Visibility.Collapsed;
        _captureTimer.Stop();

        _isPreviewRunning = false;

        StartStopButton.Content = "Start Preview";
        PreviewImage.Source = null;

        EmptyState.Visibility = Visibility.Visible;

        StatusText.Text = "Preview stopped.";
    }

    private async void CaptureTimer_Tick(object? sender, EventArgs e)
    {
        await CaptureFrameAsync();
    }

    private async Task CaptureFrameAsync()
    {
        if (_isCapturing || !_isPreviewRunning)
            return;

        if (MonitorComboBox.SelectedItem is not DisplayMonitor monitor)
            return;

        _isCapturing = true;

        try
        {
            var frame = await _captureService.CaptureAsync(monitor);

            if (_isPreviewRunning)
            {
                PreviewImage.Source = frame;
            }
        }
        catch (Exception ex)
        {
            StopPreview();
            StatusText.Text = $"Capture error: {ex.Message}";
        }
        finally
        {
            _isCapturing = false;
        }
    }

    private async void MonitorComboBox_SelectionChanged(
        object sender, SelectionChangedEventArgs e)
    {
        if (_isPreviewRunning)
            await CaptureFrameAsync();
    }

    private void TestMouse_Click(object sender, RoutedEventArgs e)
    {
        if (!_isPreviewRunning)
        {
            StatusText.Text = "Start the preview first.";
            return;
        }

        double centerX = PreviewImage.ActualWidth / 2;
        double centerY = PreviewImage.ActualHeight / 2;

        Canvas.SetLeft(RemoteCursor, centerX);
        Canvas.SetTop(RemoteCursor, centerY);

        StatusText.Text = "Virtual cursor positioned at display center.";
    }

    // Converte a posição clicada na pré-visualização
    // para as coordenadas reais do monitor.

    private void PreviewImage_MouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (!_isPreviewRunning ||
            MonitorComboBox.SelectedItem is not DisplayMonitor monitor)
            return;

        WpfPoint position = e.GetPosition(PreviewImage);

        if (!CoordinateMapper.TryMapToMonitor(
            position,
            PreviewImage.ActualWidth,
            PreviewImage.ActualHeight,
            monitor.Width,
            monitor.Height,
            out WpfPoint mappedPosition,
            out _))
        {
            return;
        }

        int targetX = monitor.Left + (int)mappedPosition.X;
        int targetY = monitor.Top + (int)mappedPosition.Y;

        try
        {
            switch (e.ChangedButton)
            {
                case MouseButton.Left:
                    _inputService.LeftClickAt(targetX, targetY);
                    break;

                case MouseButton.Right:
                    _inputService.RightClickAt(targetX, targetY);
                    break;

                default:
                    return;
            }

            StatusText.Text =
                $"Click sent | X: {targetX} | Y: {targetY}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Input error: {ex.Message}";
        }

        e.Handled = true;
    }


    private void PreviewImage_MouseWheel(
        object sender,
        MouseWheelEventArgs e)
    {
        if (!_isPreviewRunning ||
            MonitorComboBox.SelectedItem is not DisplayMonitor monitor)
            return;

        WpfPoint position = e.GetPosition(PreviewImage);

        if (!CoordinateMapper.TryMapToMonitor(
            position,
            PreviewImage.ActualWidth,
            PreviewImage.ActualHeight,
            monitor.Width,
            monitor.Height,
            out WpfPoint mappedPosition,
            out _))
        {
            return;
        }

        int targetX = monitor.Left + (int)mappedPosition.X;
        int targetY = monitor.Top + (int)mappedPosition.Y;

        try
        {
            _inputService.ScrollAt(targetX, targetY, e.Delta);
            StatusText.Text =
                $"Scroll sent | X: {targetX} | Y: {targetY}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Scroll error: {ex.Message}";
        }

        e.Handled = true;
    }


    protected override void OnClosed(EventArgs e)
    {
        _captureTimer.Stop();
        base.OnClosed(e);
    }
}