using System.Globalization;

namespace Sdvig
{
    // One shared denomination. Quantities in a backpack are never money.
    public static class Rubles
    {
        public const int Unit = 8000;
        public const int ScrapPrice = Unit;
        public const int ShelfDiscount = Unit;
        static readonly NumberFormatInfo Digits = new NumberFormatInfo { NumberGroupSeparator = "\u00a0" };

        public static string Format(long amount) => amount.ToString("#,0", Digits) + "\u00a0руб.";
        public static string Gain(long amount) => (amount > 0 ? "+" : "") + Format(amount);
        public static long Scrap(int count) => (long)count * ScrapPrice;

        // For stock priced per ten, splitting a stack cannot raise the total price.
        public static int Sale(string key, int price, int quantity) =>
            checked(price * quantity / (key == "nails" || key.StartsWith("ammo", System.StringComparison.Ordinal) ? 10 : 1));
    }
}
