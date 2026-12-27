using Microsoft.Extensions.DependencyInjection;
using StclMonitor.MainApp;
using StclMonitor.Services;
using StclMonitor.ViewModels.Pages;

namespace StclMonitor.Bootstrap;

public static class Bootstrapper
{
    public static void RegisterCommonServices(IServiceCollection collection)
    {
        collection.AddSingleton<ActivityLog>();
        collection.AddSingleton<DialogService>();
        collection.AddSingleton<DeviceSession>();
        collection.AddSingleton<ScanRecorder>();
        collection.AddSingleton<MainViewModel>();

        // 페이지는 편집 중인 값과 그래프 기록을 계속 들고 있어야 해서 모두 Singleton
        collection.AddSingleton<HomePageViewModel>();
        collection.AddSingleton<AcquisitionPageViewModel>();
        collection.AddSingleton<LockPageViewModel>();
        collection.AddSingleton<BoardPageViewModel>();

        collection.AddSingleton<Func<Type, PageViewModel>>(x => type => (PageViewModel)x.GetRequiredService(type));
        collection.AddSingleton<PageFactory>();
    }
}
