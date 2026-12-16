using KidLock.UI;

namespace KidLock;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        using var mutex = SingleInstance.Acquire(out bool isFirst);
        if (!isFirst)
        {
            try { Localization.L.Language = Config.AppSettings.Load().Language; }
            catch (Exception) { /* остается язык по умолчанию */ }
            SingleInstance.Send(args);
            return;
        }

        Application.Run(new AppController(args));
    }
}
