using System;
using System.Globalization;
using System.Windows.Data;

namespace PCMAXX
{
    // Ekran okuyucu her satırda yalnızca "Güncelle" demesin diye düğmenin adına satırınki eklenir: "Güncelle: Realtek Audio"
    public sealed class RowName : IValueConverter
    {
        public static readonly RowName Of = new RowName();

        public object Convert(object value, Type type, object action, CultureInfo culture) { return action + ": " + value; }
        public object ConvertBack(object value, Type type, object action, CultureInfo culture) { throw new NotSupportedException(); }
    }
}
