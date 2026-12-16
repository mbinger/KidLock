using KidLock.Config;
using KidLock.Input;
using KidLock.Localization;
using KidLock.Power;
using Microsoft.Win32;

namespace KidLock.UI;

/// Владеет иконкой в трее, окном, блокировкой и таймером.
public sealed class AppController : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "KidLock";

    private readonly NotifyIcon _tray;
    private readonly MainForm _form;
    private readonly LockIndicator _indicator = new();
    private readonly InputLockService _inputLock;
    private readonly SynchronizationContext _ui;
    private readonly System.Windows.Forms.Timer _configTimer = new() { Interval = 1000 };
    private DateTime _configStamp;

    private readonly ToolStripMenuItem _openItem = new();
    private readonly ToolStripMenuItem _shutdownItem = new();
    private readonly ToolStripMenuItem _cancelItem = new();
    private readonly ToolStripMenuItem _lockItem = new();
    private readonly ToolStripMenuItem _autostartItem = new();
    private readonly ToolStripMenuItem _exitItem = new();

    public ShutdownScheduler Scheduler { get; } = new();

    public AppController(string[] args)
    {
        if (SynchronizationContext.Current is not WindowsFormsSynchronizationContext)
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        _ui = SynchronizationContext.Current!;

        _inputLock = new InputLockService(_ui);
        _inputLock.StateChanged += () => _indicator.Visible = _inputLock.IsLocked;
        _inputLock.UnlockedByHotkey += () => _tray!.ShowBalloonTip(3000, "KidLock",
            L.T("Unlocked", "Разблокировано"), ToolTipIcon.Info);

        Scheduler.Warning += () => _tray!.ShowBalloonTip(3000, "KidLock",
            L.T("The computer will shut down in 30 seconds", "Через 30 секунд компьютер будет выключен"),
            ToolTipIcon.Warning);

        Scheduler.Scheduled += deadline => _tray!.ShowBalloonTip(3000, "KidLock",
            L.T($"The computer will shut down at {deadline:HH:mm}", $"Компьютер будет выключен в {deadline:HH:mm}"),
            ToolTipIcon.Info);
        Scheduler.Cancelled += () => _tray!.ShowBalloonTip(3000, "KidLock",
            L.T("The scheduled shutdown has been cancelled", "Запланированное выключение компьютера отменено"),
            ToolTipIcon.Info);

        _form = new MainForm(this);

        _openItem.Click += (_, _) => ShowWindow();
        _cancelItem.Click += (_, _) => Scheduler.Cancel();
        _lockItem.Click += (_, _) => Lock();
        _exitItem.Click += (_, _) => ExitThread();
        _autostartItem.Checked = IsAutostartEnabled();
        _autostartItem.Click += (_, _) =>
        {
            SetAutostart(!_autostartItem.Checked);
            _autostartItem.Checked = IsAutostartEnabled();
        };

        var menu = new ContextMenuStrip();
        menu.Items.AddRange([
            _openItem, _shutdownItem, _cancelItem, _lockItem,
            new ToolStripSeparator(),
            _autostartItem, _exitItem,
        ]);

        // "Отменить выключение" есть в меню, только пока выключение запланировано.
        _cancelItem.Available = Scheduler.Deadline is not null;
        Scheduler.Changed += () => _cancelItem.Available = Scheduler.Deadline is not null;

        ApplySettings(LoadSettings());

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Shield,
            Text = "KidLock",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => ShowWindow();

        if (!args.Contains("--tray"))
            ShowWindow();
        if (args.Length > 0)
            _ui.Post(_ => Execute(args), null);

        _configTimer.Tick += (_, _) => ReloadConfigIfChanged();
        _configTimer.Start();

        SingleInstance.Listen(received => _ui.Post(_ => Execute(received), null));
    }

    public void Lock()
    {
        if (_inputLock.IsLocked) return;

        // config.json перечитывается при каждой блокировке, перезапуск не нужен.
        var settings = LoadSettings();
        ApplySettings(settings);
        try
        {
            var hotkey = Hotkey.Parse(settings.UnlockHotkey);
            if (!ConfirmLayout(hotkey, settings.UnlockHotkey)) return;
            // Окно закрываем в трей до установки хуков.
            _form.Close();
            _inputLock.Lock(hotkey);
            _tray.ShowBalloonTip(3000, "KidLock", L.T("Locked", "Заблокировано"), ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            MessageBox.Show(L.T("Failed to lock input: ", "Не удалось заблокировать ввод: ") + ex.Message, "KidLock");
            ShowWindow();
        }
    }

    /// Подхватывает правки config.json, сделанные при работающей программе.
    private void ReloadConfigIfChanged()
    {
        if (File.GetLastWriteTimeUtc(AppSettings.FilePath) == _configStamp) return;
        try
        {
            _configStamp = File.GetLastWriteTimeUtc(AppSettings.FilePath);
            var settings = AppSettings.Load();
            Hotkey.Parse(settings.UnlockHotkey);
            L.Language = settings.Language;
            ApplySettings(settings);
        }
        catch (Exception ex)
        {
            // Оставляем прежние кнопки, пока файл не исправят.
            _tray.ShowBalloonTip(3000, "KidLock",
                L.T("Error in config.json: ", "Ошибка в config.json: ") + ex.Message, ToolTipIcon.Error);
        }
    }

    public void SetLanguage(string language)
    {
        try
        {
            var settings = AppSettings.Load();
            settings.Language = language;
            settings.Save();
        }
        catch (Exception ex)
        {
            // Испорченный конфиг не перезаписываем, язык сменится только до перезапуска.
            MessageBox.Show(L.T("Failed to save the language: ", "Не удалось сохранить язык: ") + ex.Message, "KidLock");
        }

        L.Language = language;
        ApplySettings(LoadSettings(keepLanguageOnError: true));
    }

    private void ApplySettings(AppSettings settings)
    {
        _openItem.Text = L.T("Open", "Открыть");
        _cancelItem.Text = L.T("Cancel shutdown", "Отменить выключение");
        _lockItem.Text = L.T("Lock", "Заблокировать");
        _autostartItem.Text = L.T("Start with Windows", "Запускать вместе с Windows");
        _exitItem.Text = L.T("Exit", "Выход");
        _form.ApplySettings(settings);

        _shutdownItem.Text = L.T("Shut down the computer in", "Выключить компьютер через");
        foreach (var old in _shutdownItem.DropDownItems.Cast<ToolStripItem>().ToArray())
            old.Dispose();
        foreach (var minutes in settings.TimerPresetsMinutes)
            _shutdownItem.DropDownItems.Add(L.T($"{minutes} min", $"{minutes} мин"), null,
                (_, _) => Scheduler.Schedule(minutes));
    }

    private static bool ConfirmLayout(Hotkey hotkey, string hotkeyText)
    {
        var russianChar = KeyboardLayout.GetRussianCharFor(hotkey.Key, KeyboardLayout.Current());
        if (russianChar is null) return true;

        var message = L.T(
            $"The current keyboard layout is Russian, it has no letter {hotkey.Key}.\n\n" +
            $"Unlock combination: {hotkeyText}\n" +
            $"In this layout the {hotkey.Key} key is labeled \"{russianChar}\".\n\n" +
            "It is safer to switch to English first. Lock anyway?",
            $"Сейчас включена русская раскладка, в ней нет буквы {hotkey.Key}.\n\n" +
            $"Комбинация разблокировки: {hotkeyText}\n" +
            $"В этой раскладке на клавише {hotkey.Key} находится буква «{russianChar}».\n\n" +
            "Надежнее сначала переключиться на английскую. Все равно заблокировать?");

        return MessageBox.Show(message, "KidLock", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    private void Execute(string[] args)
    {
        if (args.Length == 0)
        {
            ShowWindow();
            return;
        }

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--lock":
                    Lock();
                    break;
                case "--cancel":
                    Scheduler.Cancel();
                    break;
                case "--shutdown":
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], out int minutes)
                        && minutes is > 0 and <= 10080)
                    {
                        Scheduler.Schedule(minutes);
                        i++;
                    }
                    else
                        MessageBox.Show(L.T("Specify the number of minutes after --shutdown, for example: --shutdown 30",
                            "После --shutdown укажите число минут, например: --shutdown 30"), "KidLock");
                    break;
            }
        }
    }

    private void ShowWindow()
    {
        if (_inputLock.IsLocked) return;
        _form.Show();
        _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    private AppSettings LoadSettings(bool keepLanguageOnError = false)
    {
        _configStamp = File.GetLastWriteTimeUtc(AppSettings.FilePath);
        try
        {
            var settings = AppSettings.Load();
            L.Language = settings.Language;
            Hotkey.Parse(settings.UnlockHotkey);
            return settings;
        }
        catch (Exception ex)
        {
            if (!keepLanguageOnError)
                MessageBox.Show(L.T(
                    $"Error in {AppSettings.FilePath}:\n{ex.Message}\n\nUsing default settings.",
                    $"Ошибка в {AppSettings.FilePath}:\n{ex.Message}\n\nИспользую настройки по умолчанию."), "KidLock");
            return new AppSettings { Language = L.Language };
        }
    }

    private static bool IsAutostartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) is not null;
    }

    private static void SetAutostart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" --tray");
        else
            key.DeleteValue(RunValue, throwOnMissingValue: false);
    }

    protected override void ExitThreadCore()
    {
        _configTimer.Dispose();
        _inputLock.Dispose();
        Scheduler.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
