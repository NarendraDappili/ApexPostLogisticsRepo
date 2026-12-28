using System.Diagnostics;
using System.Windows.Input;
using ApexPost.Branch.Models;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The camera with a frame over it. It hands each code to <see cref="ScannedCommand"/> while <see cref="IsScanning"/>;
/// what the code means is for the ViewModel. The barcode library is used only here and in BarcodeView.
/// </summary>
public partial class CameraScanner : ContentView
{
    public static readonly BindableProperty IsCameraOnProperty =
        BindableProperty.Create(nameof(IsCameraOn), typeof(bool), typeof(CameraScanner), false, propertyChanged: OnCameraChanged);

    public static readonly BindableProperty IsScanningProperty =
        BindableProperty.Create(nameof(IsScanning), typeof(bool), typeof(CameraScanner), false, propertyChanged: OnScanningChanged);

    public static readonly BindableProperty IsTorchOnProperty =
        BindableProperty.Create(nameof(IsTorchOn), typeof(bool), typeof(CameraScanner), false, propertyChanged: OnTorchChanged);

    public static readonly BindableProperty OutcomeProperty =
        BindableProperty.Create(nameof(Outcome), typeof(ScanOutcome), typeof(CameraScanner), ScanOutcome.None);

    public static readonly BindableProperty StatusProperty =
        BindableProperty.Create(nameof(Status), typeof(string), typeof(CameraScanner), string.Empty);

    public static readonly BindableProperty ScannedCommandProperty =
        BindableProperty.Create(nameof(ScannedCommand), typeof(ICommand), typeof(CameraScanner));

    // A code has left the picture after this many pictures without it, and at least this long. The time alone is not
    // enough: a slow device may need seconds for one picture. The pictures alone are not either: a fast one takes many
    // in a second, and a shaking hand spoils a few.
    private const int PicturesWithout = 5;
    private static readonly TimeSpan TimeWithout = TimeSpan.FromSeconds(1.5);

    private readonly Stopwatch _time = new();
    private string? _lastCode;
    private long _lastSeen;
    private int _pictures;
    private CameraBarcodeReaderView? _camera;

    public CameraScanner()
    {
        InitializeComponent();
    }

    /// <summary>Set it only once the user has allowed the camera: that is when the camera starts.</summary>
    public bool IsCameraOn
    {
        get => (bool)GetValue(IsCameraOnProperty);
        set => SetValue(IsCameraOnProperty, value);
    }

    /// <summary>Whether codes are read. While false the picture stays, for example during a look-up.</summary>
    public bool IsScanning
    {
        get => (bool)GetValue(IsScanningProperty);
        set => SetValue(IsScanningProperty, value);
    }

    public bool IsTorchOn
    {
        get => (bool)GetValue(IsTorchOnProperty);
        set => SetValue(IsTorchOnProperty, value);
    }

    /// <summary>The colour of the frame: green, red or neither.</summary>
    public ScanOutcome Outcome
    {
        get => (ScanOutcome)GetValue(OutcomeProperty);
        set => SetValue(OutcomeProperty, value);
    }

    /// <summary>The line under the frame.</summary>
    public string Status
    {
        get => (string)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    /// <summary>Runs with a <see cref="ScanReading"/> for each code, on the main thread.</summary>
    public ICommand? ScannedCommand
    {
        get => (ICommand?)GetValue(ScannedCommandProperty);
        set => SetValue(ScannedCommandProperty, value);
    }

    private static void OnCameraChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var scanner = (CameraScanner)bindable;
        if ((bool)newValue) scanner.StartCamera();
        else scanner.StopCamera();
    }

    private static void OnScanningChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var scanner = (CameraScanner)bindable;
        scanner._time.Reset();
        // The pictures of the pause were not read, so they say nothing about the code.
        scanner.See();
        scanner._camera?.IsDetecting = (bool)newValue;
    }

    private static void OnTorchChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((CameraScanner)bindable)._camera?.IsTorchOn = (bool)newValue;

    private void OnTorchClicked(object? sender, EventArgs e) => IsTorchOn = !IsTorchOn;

    // Made here and not in the XAML: a camera view opens the camera as soon as it exists, allowed or not.
    private void StartCamera()
    {
        if (_camera is not null) return;
        _camera = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions
            {
                Formats = BarcodeFormat.QrCode | BarcodeFormat.Code128,
                AutoRotate = true,
                Multiple = false,
            },
            IsDetecting = IsScanning,
        };
        _camera.FrameReady += OnFrameReady;
        _camera.BarcodesDetected += OnBarcodesDetected;
        CameraHost.Content = _camera;
    }

    private void StopCamera()
    {
        if (_camera is null) return;
        IsTorchOn = false;
        _camera.FrameReady -= OnFrameReady;
        _camera.BarcodesDetected -= OnBarcodesDetected;
        CameraHost.Content = null;
        // This is what gives the camera back to the device.
        _camera.Handler?.DisconnectHandler();
        _camera = null;
    }

    // The clock starts with the first picture, so it measures the reading and not the start of the camera.
    private void OnFrameReady(object? sender, CameraFrameBufferEventArgs e)
    {
        if (!_time.IsRunning) _time.Start();
        _pictures++;
    }

    private void See()
    {
        _lastSeen = Stopwatch.GetTimestamp();
        _pictures = 0;
    }

    // Both events come on the camera's own thread.
    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        if (e.Results.FirstOrDefault()?.Value is not { Length: > 0 } text) return;
        var isStillInView = text == _lastCode && (_pictures <= PicturesWithout || Stopwatch.GetElapsedTime(_lastSeen) < TimeWithout);
        _lastCode = text;
        See();
        var reading = new ScanReading(text, _time.Elapsed) { IsStillInView = isStillInView };
        Dispatcher.Dispatch(() =>
        {
            // The camera may have read the same code twice before the first one was handled.
            if (IsScanning && ScannedCommand?.CanExecute(reading) == true) ScannedCommand.Execute(reading);
        });
    }
}
