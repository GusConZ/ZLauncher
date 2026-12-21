using System.Globalization;
using System.Windows.Data;
using GCraft.App.ViewModels;

namespace GCraft.App.Views;

public sealed class ServerStatusConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [string id, IReadOnlyDictionary<string, ServerStatusCard> cards] &&
        cards.TryGetValue(id, out var card) ? card : null;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
