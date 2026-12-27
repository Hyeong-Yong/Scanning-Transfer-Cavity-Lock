using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Metadata;
using Microsoft.Extensions.DependencyInjection;
using StclMonitor.Bootstrap;
using StclMonitor.Services;
using StclMonitor.ViewModels.Pages;
using StclMonitor.Views;

[assembly: XmlnsDefinition("https://github.com/avaloniaui", "StclMonitor.Controls")]

namespace StclMonitor;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        var collection = new ServiceCollection();
        Bootstrapper.RegisterCommonServices(collection);
        var services = collection.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = services.GetRequiredService<MainViewModel>()
            };
            desktop.Exit += (_, _) =>
            {
                services.GetRequiredService<DeviceSession>().Dispose();
                services.GetRequiredService<ScanRecorder>().Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
