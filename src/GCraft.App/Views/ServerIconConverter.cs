using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GCraft.App.Views;

public sealed class ServerIconConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [string id, IReadOnlyDictionary<string, ImageSource> icons] &&
        icons.TryGetValue(id, out var image) ? image : null;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
