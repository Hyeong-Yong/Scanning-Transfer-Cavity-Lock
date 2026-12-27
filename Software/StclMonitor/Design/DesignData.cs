using Microsoft.Extensions.DependencyInjection;
using StclMonitor.Bootstrap;
using StclMonitor.ViewModels.Pages;

namespace StclMonitor.Design;

/// <summary>디자이너 미리보기용. 앱과 같은 서비스를 쓴다.</summary>
public static class DesignData
{
    private static readonly IServiceProvider Services;

    static DesignData()
    {
        var collection = new ServiceCollection();
        Bootstrapper.RegisterCommonServices(collection);
        Services = collection.BuildServiceProvider();
    }

    public static MainViewModel MainViewModel => Services.GetRequiredService<MainViewModel>();
    public static HomePageViewModel HomePageViewModel => Services.GetRequiredService<HomePageViewModel>();
    public static AcquisitionPageViewModel AcquisitionPageViewModel => Services.GetRequiredService<AcquisitionPageViewModel>();
    public static LockPageViewModel LockPageViewModel => Services.GetRequiredService<LockPageViewModel>();
    public static BoardPageViewModel BoardPageViewModel => Services.GetRequiredService<BoardPageViewModel>();
}
