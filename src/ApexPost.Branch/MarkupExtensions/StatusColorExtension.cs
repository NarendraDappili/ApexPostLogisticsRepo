using ApexPost.Branch.Converters;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.MarkupExtensions;

/// <summary>
/// The app's own markup extension: the colour of a fixed status, such as
/// <c>Accent="{ext:StatusColor Delivered}"</c>. A page that shows a status from its data binds with
/// <see cref="StatusToColorConverter"/> instead; both read the same colours. Compared with a StaticResource key, the
/// status name is checked when the page is compiled.
/// </summary>
[ContentProperty(nameof(Status))]
[AcceptEmptyServiceProvider]
public sealed class StatusColorExtension : IMarkupExtension<Color>
{
    public ShipmentStatus Status { get; set; }

    public Color ProvideValue(IServiceProvider serviceProvider) => StatusToColorConverter.ColorOf(Status);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
