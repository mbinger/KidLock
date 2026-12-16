using System.ComponentModel;
using System.Runtime.InteropServices;
using static KidLock.Input.NativeMethods;

namespace KidLock.Input;

/// Блокирует клавиатуру и мышь глобальными низкоуровневыми хуками.
/// Все методы вызываются из UI-потока, колбэки хуков приходят в него же.
public sealed class InputLockService : IDisposable
{
    // Делегаты храним в полях, иначе их соберет GC, пока хук активен.
    private readonly HookProc _keyboardProc;
    private readonly HookProc _mouseProc;
    private readonly WinEventProc _desktopProc;
    private readonly SynchronizationContext _ui;

    private IntPtr _keyboardHook, _mouseHook, _desktopHook;
    private Hotkey? _hotkey;

    // Клавиши, нажатые уже во время блокировки.
    private readonly HashSet<Keys> _down = [];
    // Клавиши, зажатые в момент блокировки: их отпускание надо пропустить, иначе они "залипнут".
    private readonly HashSet<Keys> _heldBefore = [];
    private Keys _pendingUnlock = Keys.None;
    // Где был курсор до блокировки, чтобы вернуть его после.
    private Point? _savedCursor;

    public bool IsLocked => _keyboardHook != IntPtr.Zero;
    public event Action? StateChanged;
    public event Action? UnlockedByHotkey;

    public InputLockService(SynchronizationContext ui)
    {
        _ui = ui;
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;
        _desktopProc = OnDesktopSwitch;
    }

    public void Lock(Hotkey hotkey)
    {
        if (IsLocked) return;

        _hotkey = hotkey;
        _pendingUnlock = Keys.None;
        _down.Clear();
        _heldBefore.Clear();
        for (int vk = 8; vk < 255; vk++)
            if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                _heldBefore.Add((Keys)vk);

        var module = GetModuleHandle(null);
        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, module, 0);
        if (_keyboardHook == IntPtr.Zero)
            throw new Win32Exception();

        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, module, 0);
        if (_mouseHook == IntPtr.Zero)
        {
            var error = new Win32Exception();
            Release();
            throw error;
        }

        // Ctrl+Alt+Del, Win+L, UAC переключают рабочий стол - в этом случае снимаем блокировку.
        _desktopHook = SetWinEventHook(EVENT_SYSTEM_DESKTOPSWITCH, EVENT_SYSTEM_DESKTOPSWITCH,
            IntPtr.Zero, _desktopProc, 0, 0, WINEVENT_OUTOFCONTEXT);

        ParkCursor();
        StateChanged?.Invoke();
    }

    /// Уводим курсор в правый нижний пиксель самого правого монитора: стрелка оказывается за краем.
    private void ParkCursor()
    {
        _savedCursor = Cursor.Position;
        var bounds = Screen.AllScreens
            .Select(s => s.Bounds)
            .OrderByDescending(b => b.Right).ThenByDescending(b => b.Bottom)
            .First();
        Cursor.Position = new Point(bounds.Right - 1, bounds.Bottom - 1);
    }

    public void Unlock()
    {
        if (!IsLocked) return;
        Release();
        StateChanged?.Invoke();
    }

    private void Release()
    {
        if (_keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(_keyboardHook);
        if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
        if (_desktopHook != IntPtr.Zero) UnhookWinEvent(_desktopHook);
        _keyboardHook = _mouseHook = _desktopHook = IntPtr.Zero;

        if (_savedCursor is { } position)
        {
            Cursor.Position = position;
            _savedCursor = null;
        }
    }

    private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

        var key = (Keys)Marshal.ReadInt32(lParam); // vkCode - первое поле KBDLLHOOKSTRUCT
        bool isUp = wParam == WM_KEYUP || wParam == WM_SYSKEYUP;

        if (isUp)
        {
            if (_heldBefore.Remove(key))
                return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

            _down.Remove(key);
            // Разблокируем на отпускании, чтобы автоповтор "U" не улетел в активное окно.
            if (key == _pendingUnlock)
            {
                _pendingUnlock = Keys.None;
                _ui.Post(_ =>
                {
                    if (!IsLocked) return;
                    Unlock();
                    UnlockedByHotkey?.Invoke();
                }, null);
            }
        }
        else if (!_heldBefore.Contains(key))
        {
            if (_down.Add(key) && _hotkey!.Matches(key, _down))
                _pendingUnlock = key;
        }

        return 1;
    }

    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam) =>
        nCode < 0 ? CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam) : 1;

    private void OnDesktopSwitch(IntPtr hook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint thread, uint time) => Unlock();

    public void Dispose() => Release();
}
