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

private void PreviewImage_MouseMove(object sender, WpfMouseEventArgs e){
    if (!_isPreviewRunning ||
        MonitorComboBox.SelectedItem is not DisplayMonitor monitor)
        return;

    // Posição do rato dentro da preview
    WpfPoint position = e.GetPosition(PreviewImage);

    // Limitar a posição aos limites da imagem
    double x = Math.Clamp(position.X, 0, PreviewImage.ActualWidth - 1);
    double y = Math.Clamp(position.Y, 0, PreviewImage.ActualHeight - 1);

    // Converter para coordenadas do monitor selecionado
    WpfPoint mappedPosition = CoordinateMapper.MapToMonitor(
        new WpfPoint(x, y),
        new Rect(0, 0, PreviewImage.ActualWidth, PreviewImage.ActualHeight),
        monitor.Width,
        monitor.Height);

    // Atualizar a posição visual do cursor
    Canvas.SetLeft(RemoteCursor, x);
    Canvas.SetTop(RemoteCursor, y);

    // Mostrar a posição correspondente no monitor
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

        var secondaryMonitor = monitors.FirstOrDefault(m => !m.IsPrimary);

        MonitorComboBox.SelectedItem =
            secondaryMonitor ?? monitors.FirstOrDefault();

        StatusText.Text = $"{monitors.Count} monitor(s) detected.";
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
        

        if (MonitorComboBox.SelectedItem is not DisplayMonitor)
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

    if (PreviewImage.ActualWidth <= 1 ||
        PreviewImage.ActualHeight <= 1)
        return;

    WpfPoint position = e.GetPosition(PreviewImage);

    WpfPoint mappedPosition = CoordinateMapper.MapToMonitor(
        position,
        new Rect(
            0,
            0,
            PreviewImage.ActualWidth,
            PreviewImage.ActualHeight
        ),
        monitor.Width,
        monitor.Height
    );

    int targetX = monitor.Left + (int)mappedPosition.X;
    int targetY = monitor.Top + (int)mappedPosition.Y;

    try
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            _inputService.LeftClickAt(targetX, targetY);
        }
        else if (e.ChangedButton == MouseButton.Right)
        {
            _inputService.RightClickAt(targetX, targetY);
        }
        else
        {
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

    if (PreviewImage.ActualWidth <= 1 ||
        PreviewImage.ActualHeight <= 1)
        return;

    WpfPoint position = e.GetPosition(PreviewImage);

    WpfPoint mappedPosition = CoordinateMapper.MapToMonitor(
        position,
        new Rect(
            0,
            0,
            PreviewImage.ActualWidth,
            PreviewImage.ActualHeight
        ),
        monitor.Width,
        monitor.Height
    );

    int targetX = monitor.Left + (int)mappedPosition.X;
    int targetY = monitor.Top + (int)mappedPosition.Y;

    try
    {
        _inputService.ScrollAt(targetX, targetY, e.Delta);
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