using System.Diagnostics;

namespace KidLock.Power;

/// Таймер выключения внутри процесса: ждет и вызывает shutdown /s /f /t 0.
public sealed class ShutdownScheduler : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };

    private static readonly TimeSpan WarningBefore = TimeSpan.FromSeconds(30);
    private bool _warned;

    public DateTime? Deadline { get; private set; }
    public event Action? Changed;
    /// Срабатывает один раз за 30 секунд до выключения.
    public event Action? Warning;
    /// Таймер запущен; аргумент - время выключения.
    public event Action<DateTime>? Scheduled;
    /// Активный таймер отменен пользователем (не срабатывает, когда время вышло).
    public event Action? Cancelled;

    public ShutdownScheduler()
    {
        _timer.Tick += (_, _) => Tick();
    }

    public void Schedule(int minutes)
    {
        Deadline = DateTime.Now.AddMinutes(minutes);
        _warned = false;
        _timer.Start();
        Changed?.Invoke();
        Scheduled?.Invoke(Deadline.Value);
    }

    public void Cancel()
    {
        if (Deadline is null) return;
        Reset();
        Cancelled?.Invoke();
    }

    private void Reset()
    {
        _timer.Stop();
        Deadline = null;
        Changed?.Invoke();
    }

    private void Tick()
    {
        if (Deadline is not { } deadline) return;

        var now = DateTime.Now;
        if (now < deadline)
        {
            if (!_warned && deadline - now <= WarningBefore)
            {
                _warned = true;
                Warning?.Invoke();
            }
            Changed?.Invoke();
            return;
        }

        Reset();
        try
        {
            Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /f /t 0")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(KidLock.Localization.L.T("Failed to shut down the computer: ", "Не удалось выключить компьютер: ") + ex.Message, "KidLock");
        }
    }

    public void Dispose() => _timer.Dispose();
}
