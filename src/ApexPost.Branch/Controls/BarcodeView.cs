using ZXing;
using ZXing.Common;

namespace ApexPost.Branch.Controls;

/// <summary>The two codes on a label.</summary>
public enum BarcodeKind
{
    QrCode,
    Code128,
}

/// <summary>
/// Draws a code with the encoder of the barcode library. The library's own view is not used: on Windows it fails with
/// "Unable to expand length of this stream". Drawing here also puts each bar on whole pixels, so its edges are sharp.
/// </summary>
public sealed partial class BarcodeView : GraphicsView, IDrawable
{
    public static readonly BindableProperty KindProperty =
        BindableProperty.Create(nameof(Kind), typeof(BarcodeKind), typeof(BarcodeView), BarcodeKind.QrCode, propertyChanged: OnChanged);

    public static readonly BindableProperty TextProperty =
        BindableProperty.Create(nameof(Text), typeof(string), typeof(BarcodeView), propertyChanged: OnChanged);

    public static readonly BindableProperty InkProperty =
        BindableProperty.Create(nameof(Ink), typeof(Color), typeof(BarcodeView), Colors.Black, propertyChanged: OnChanged);

    // The empty border a scanner needs around a code, in modules, by the standard of each.
    private const int QrQuietZone = 4;
    private const int Code128QuietZone = 10;

    private BitMatrix? _pattern;

    public BarcodeView()
    {
        Drawable = this;
    }

    public BarcodeKind Kind
    {
        get => (BarcodeKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>What the code says. Nothing is drawn while it is empty.</summary>
    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public Color Ink
    {
        get => (Color)GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (_pattern is not { } pattern) return;
        var density = canvas.DisplayScale;
        var isQr = Kind == BarcodeKind.QrCode;
        var quiet = isQr ? QrQuietZone : Code128QuietZone;
        var room = isQr ? Math.Min(dirtyRect.Width, dirtyRect.Height) : dirtyRect.Width;
        // The width of one module: as many whole pixels as fit.
        var module = MathF.Max(1, MathF.Floor(room * density / (pattern.Width + (2 * quiet)))) / density;
        var left = MathF.Round((dirtyRect.Width - (pattern.Width * module)) / 2 * density) / density;
        var top = isQr ? MathF.Round((dirtyRect.Height - (pattern.Height * module)) / 2 * density) / density : 0;
        var rowHeight = isQr ? module : dirtyRect.Height;

        canvas.Antialias = false;
        canvas.FillColor = Ink;
        for (var y = 0; y < (isQr ? pattern.Height : 1); y++)
        {
            for (var x = 0; x < pattern.Width; x++)
            {
                // Neighbours are drawn as one bar, so there is no hairline between them.
                var start = x;
                while (x < pattern.Width && pattern[x, y]) x++;
                if (x > start) canvas.FillRectangle(left + (start * module), top + (y * module), (x - start) * module, rowHeight);
            }
        }
    }

    private static void OnChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (BarcodeView)bindable;
        view._pattern = string.IsNullOrEmpty(view.Text) ? null : Encode(view.Kind, view.Text);
        view.Invalidate();
    }

    // Without a size, the encoder makes each module one point of the pattern.
    private static BitMatrix Encode(BarcodeKind kind, string text) =>
        new BarcodeWriterGeneric
        {
            Format = kind == BarcodeKind.QrCode ? BarcodeFormat.QR_CODE : BarcodeFormat.CODE_128,
            Options = new EncodingOptions { Margin = 0, PureBarcode = true },
        }.Encode(text);
}
