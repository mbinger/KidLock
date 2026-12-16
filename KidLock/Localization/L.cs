namespace KidLock.Localization;

/// Язык интерфейса. Строки задаются парами прямо на месте использования: L.T("en", "ru").
public static class L
{
    private static string _language = "en";

    public static string Language
    {
        get => _language;
        set => _language = string.Equals(value, "ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en";
    }

    public static string T(string en, string ru) => _language == "ru" ? ru : en;
}
