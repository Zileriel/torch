using System.Windows;

namespace Torch.Editor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--package", var project, var profile, var output])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                Torch.Tooling.DesktopPackager.PublishAsync(project, profile, output, Console.WriteLine).GetAwaiter().GetResult();
                Shutdown(0);
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); Shutdown(1); }
            return;
        }
        if (e.Args is ["--play", var scene])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try { CourtyardRuntime.Run(scene); }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); }
            Shutdown();
            return;
        }
        new MainWindow().Show();
    }
}
