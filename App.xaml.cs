using System.Windows;

namespace SystemWidget;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            var ex = args.Exception;
            while (ex.InnerException != null)
            {
                ex = ex.InnerException;
            }

            System.Windows.MessageBox.Show(
                $"Виникла помилка: {ex.Message}",
                "System Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };
    }
}
