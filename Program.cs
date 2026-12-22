using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using VramGuard.UI;

namespace VramGuard;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Keep VRAM Guard itself at 0 MB of dedicated GPU VRAM
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var app = new Application
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose
        };

        app.DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(
                $"Unexpected error:\n{e.Exception.Message}",
                "VRAM Guard",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            e.Handled = true;
        };

        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("VramGuard.UI.MainWindow.xaml")
            ?? throw new InvalidOperationException("Embedded MainWindow.xaml resource not found.");

        var window = (Window)XamlReader.Load(stream);
        _ = new MainController(window);

        app.Run(window);
    }
}
