using KidLock.Localization;

namespace KidLock.Input;

public sealed record Hotkey(bool Ctrl, bool Alt, bool Shift, bool Win, Keys Key)
{
    public static Hotkey Parse(string? text)
    {
        bool ctrl = false, alt = false, shift = false, win = false;
        Keys? key = null;

        foreach (var part in (text ?? "").Split('+', StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": ctrl = true; break;
                case "alt": alt = true; break;
                case "shift": shift = true; break;
                case "win": win = true; break;
                default:
                    if (key is not null)
                        throw new FormatException(L.T($"The combination \"{text}\" has more than one main key.",
                            $"В комбинации \"{text}\" больше одной основной клавиши."));
                    var name = part.Length == 1 && char.IsAsciiDigit(part[0]) ? "D" + part : part;
                    if (name.Length == 0 || char.IsAsciiDigit(name[0])
                        || !Enum.TryParse(name, ignoreCase: true, out Keys parsed)
                        || !Enum.IsDefined(parsed)
                        || parsed is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu)
                        throw new FormatException(L.T($"Unknown key \"{part}\" in the combination \"{text}\".",
                            $"Неизвестная клавиша \"{part}\" в комбинации \"{text}\"."));
                    key = parsed;
                    break;
            }
        }

        if (key is null)
            throw new FormatException(L.T($"The combination \"{text}\" has no main key (for example, U).",
                $"В комбинации \"{text}\" нет основной клавиши (например, U)."));

        return new Hotkey(ctrl, alt, shift, win, key.Value);
    }

    public bool Matches(Keys pressed, IReadOnlySet<Keys> down) =>
        pressed == Key
        && Ctrl == (down.Contains(Keys.LControlKey) || down.Contains(Keys.RControlKey))
        && Alt == (down.Contains(Keys.LMenu) || down.Contains(Keys.RMenu))
        && Shift == (down.Contains(Keys.LShiftKey) || down.Contains(Keys.RShiftKey))
        && Win == (down.Contains(Keys.LWin) || down.Contains(Keys.RWin));
}
