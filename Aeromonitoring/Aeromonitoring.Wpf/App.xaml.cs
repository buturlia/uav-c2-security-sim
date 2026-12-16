using System.Windows;

namespace Aeromonitoring.Wpf;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var viewModel = AppServices.CreateMainViewModel();
        var window = new MainWindow(viewModel);

        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (MainWindow is MainWindow window)
            window.DisposeViewModel();

        base.OnExit(e);
    }
}
