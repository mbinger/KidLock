using KidLock.Config;
using KidLock.Localization;

namespace KidLock.UI;

public sealed class MainForm : Form
{
    private readonly AppController _app;
    private readonly Label _shutdownHeader = new() { AutoSize = true, Margin = new Padding(3, 3, 3, 6) };
    private readonly FlowLayoutPanel _presets = new() { AutoSize = true, WrapContents = false };
    private readonly Label _status = new() { AutoSize = true, Margin = new Padding(3, 10, 3, 6) };
    private readonly Button _cancel = new() { AutoSize = true };
    private readonly Label _lockHeader = new() { AutoSize = true, Margin = new Padding(3, 20, 3, 6) };
    private readonly Button _lock = new() { AutoSize = true, Padding = new Padding(16, 6, 16, 6) };
    private readonly Label _hotkeyLabel = new() { AutoSize = true, Margin = new Padding(3, 6, 3, 16) };
    private readonly Label _languageLabel = new() { AutoSize = true, Margin = new Padding(3, 7, 6, 3) };
    private readonly ComboBox _language = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };

    public MainForm(AppController app)
    {
        _app = app;

        Text = "KidLock";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var root = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(14),
        };

        _shutdownHeader.Font = _lockHeader.Font = new Font(Font, FontStyle.Bold);
        _lock.Click += (_, _) => _app.Lock();
        _cancel.Click += (_, _) => _app.Scheduler.Cancel();

        // Порядок элементов в списке = порядок значений ниже.
        _language.Items.AddRange(["English", "Русский"]);
        _language.SelectionChangeCommitted += (_, _) =>
            _app.SetLanguage(_language.SelectedIndex == 1 ? "ru" : "en");

        var languageRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        languageRow.Controls.Add(_languageLabel);
        languageRow.Controls.Add(_language);

        root.Controls.AddRange([
            _shutdownHeader, _presets, _status, _cancel,
            _lockHeader, _lock, _hotkeyLabel,
            languageRow,
        ]);
        Controls.Add(root);

        _app.Scheduler.Changed += UpdateStatus;
    }

    public void ApplySettings(AppSettings settings)
    {
        _shutdownHeader.Text = L.T("Shut down the computer in (min)", "Выключить компьютер через (мин)");
        _cancel.Text = L.T("Cancel shutdown", "Отменить выключение");
        _lockHeader.Text = L.T("Keyboard and mouse lock", "Блокировка клавиатуры и мыши");
        _lock.Text = L.T("Lock", "Заблокировать");
        _hotkeyLabel.Text = L.T("Unlock: ", "Разблокировка: ") + settings.UnlockHotkey;
        _languageLabel.Text = L.T("Language:", "Язык:");
        _language.SelectedIndex = L.Language == "ru" ? 1 : 0;
        UpdateStatus();

        foreach (var old in _presets.Controls.Cast<Control>().ToArray())
            old.Dispose();

        foreach (var minutes in settings.TimerPresetsMinutes)
        {
            var button = new Button { Text = minutes.ToString(), Size = new Size(54, 34) };
            button.Click += (_, _) => _app.Scheduler.Schedule(minutes);
            _presets.Controls.Add(button);
        }
    }

    private void UpdateStatus()
    {
        if (_app.Scheduler.Deadline is { } deadline)
        {
            var left = deadline - DateTime.Now;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            var remaining = $"{(int)left.TotalHours}:{left:mm\\:ss}";
            _status.Text = L.T($"Shutdown at {deadline:HH:mm} ({remaining} left)",
                               $"Выключение в {deadline:HH:mm} (осталось {remaining})");
            _cancel.Enabled = true;
        }
        else
        {
            _status.Text = L.T("No shutdown scheduled", "Выключение не запланировано");
            _cancel.Enabled = false;
        }
    }

    // Сворачивание в таскбар запрещено (клик по кнопке в таскбаре, Win+Down и т.п.).
    protected override void WndProc(ref Message m)
    {
        const int WM_SYSCOMMAND = 0x0112, SC_MINIMIZE = 0xF020;
        if (m.Msg == WM_SYSCOMMAND && ((long)m.WParam & 0xFFF0) == SC_MINIMIZE)
            return;
        base.WndProc(ref m);
    }

    // Если окно свернули в обход системного меню (например, Win+D) - убираем его в трей.
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized && IsHandleCreated)
            BeginInvoke(() =>
            {
                Hide();
                WindowState = FormWindowState.Normal;
            });
    }

    // Крестик прячет окно в трей: таймер должен продолжать работать.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }
}
