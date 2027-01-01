using System;
using System.Globalization;
using Xamarin.Forms;

namespace ApexPost.Courier.Converters
{
    public class StatusToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            switch (value as string)
            {
                case "Delivered":
                    return Color.FromHex("#2E7D32");
                case "Failed":
                    return Color.FromHex("#C62828");
                default:
                    return Color.FromHex("#F2A900");
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
