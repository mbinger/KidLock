using System.Runtime.InteropServices;

namespace KidLock.Input;

public static class KeyboardLayout
{
    private const int LangRussian = 0x19;
    private const uint MAPVK_VK_TO_CHAR = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, IntPtr processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr hkl);

    public static IntPtr Current() =>
        GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero));

    /// Если раскладка русская и на ней нет латинской буквы из комбинации,
    /// возвращает символ, который находится на этой клавише (для U это "Г"). Иначе null.
    public static string? GetRussianCharFor(Keys key, IntPtr layout)
    {
        bool isRussian = ((long)layout & 0x3FF) == LangRussian;
        if (!isRussian || key < Keys.A || key > Keys.Z) return null;

        // Для русской раскладки MapVirtualKeyEx может вернуть латиницу, поэтому есть таблица ЙЦУКЕН.
        char mapped = (char)(MapVirtualKeyEx((uint)key, MAPVK_VK_TO_CHAR, layout) & 0xFFFF);
        if (mapped is >= 'Ѐ' and <= 'ӿ') return char.ToUpper(mapped).ToString();

        const string jcuken = "ФИСВУАПРШОЛДЬТЩЗЙКЫЕГМЦЧНЯ"; // клавиши A..Z
        return jcuken[key - Keys.A].ToString();
    }
}
