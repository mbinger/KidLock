using System.IO.Pipes;
using System.Text.Json;

namespace KidLock;

/// Передача аргументов командной строки уже запущенному экземпляру.
public static class SingleInstance
{
    private static readonly string Name = "KidLock-" + Environment.UserName;

    public static Mutex Acquire(out bool isFirst) => new(true, Name, out isFirst);

    public static void Send(string[] args)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(3000);
            JsonSerializer.Serialize(pipe, args);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Localization.L.T("KidLock is already running but not responding: ", "KidLock уже запущен, но не отвечает: ") + ex.Message, "KidLock");
        }
    }

    public static void Listen(Action<string[]> onArgs) => Task.Run(async () =>
    {
        while (true)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(Name, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                var args = await JsonSerializer.DeserializeAsync<string[]>(pipe);
                if (args is not null) onArgs(args);
            }
            catch (Exception)
            {
                await Task.Delay(500);
            }
        }
    });
}
