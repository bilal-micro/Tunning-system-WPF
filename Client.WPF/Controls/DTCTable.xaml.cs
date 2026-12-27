using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace Client.WPF.Controls
{
    public partial class DTCTable : UserControl
    {
        public DTCTable()
        {
            InitializeComponent();
        }
    }

    public sealed class OffsetHexConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is long)
            {
                var offset = (long)value;
                return "0x" + offset.ToString("X", CultureInfo.InvariantCulture);
            }
            return "—";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    public sealed class RawBytesHexConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var bytes = value as byte[];
            if (bytes == null || bytes.Length == 0)
            {
                return "—";
            }
            return BitConverter.ToString(bytes).Replace("-", " ");
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
