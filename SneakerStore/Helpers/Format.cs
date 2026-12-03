using System.Globalization;

namespace SneakerStore.Helpers;

public static class Format
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static string Money(decimal value) => $"{value.ToString("N0", Ru)} ₽";

    public static string Date(DateTime value) => value.ToLocalTime().ToString("dd.MM.yyyy", Ru);

    public static string DateTime(DateTime value) => value.ToLocalTime().ToString("dd.MM.yyyy HH:mm", Ru);

    public static string StatusCss(string code) => code switch
    {
        "New" => "status--new",
        "Processing" => "status--processing",
        "Shipped" => "status--shipped",
        "Delivered" => "status--delivered",
        "Cancelled" => "status--cancelled",
        _ => "status--muted"
    };

    public static string Plural(int count, string one, string few, string many)
    {
        var mod100 = Math.Abs(count) % 100;
        var mod10 = mod100 % 10;
        if (mod100 is >= 11 and <= 14)
        {
            return many;
        }

        return mod10 switch
        {
            1 => one,
            2 or 3 or 4 => few,
            _ => many
        };
    }

    public static string Items(int count) => $"{count} {Plural(count, "товар", "товара", "товаров")}";

    public static string Stock(int stock) => stock switch
    {
        <= 0 => "Нет в наличии",
        <= 3 => $"Осталось {stock} шт.",
        _ => "В наличии"
    };
}
