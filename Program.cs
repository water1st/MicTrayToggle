namespace MicTrayToggle;

internal static class Program
{
    private const string SingleInstanceMutexName = @"Local\MicTrayToggle.74F8B9B5-0B5E-4E3F-A2F4-D36D7D7F9E2A";

    [STAThread]
    private static void Main()
    {
        using Mutex singleInstanceMutex = new(false, SingleInstanceMutexName, out bool createdNew);

        if (!createdNew)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MicTrayApplicationContext());
    }
}
