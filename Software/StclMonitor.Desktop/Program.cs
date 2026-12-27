using Avalonia;
using Avalonia.Media;

namespace StclMonitor.Desktop;

internal static class Program
{
    // Avalonia 가 준비되기 전에는 Avalonia, 다른 라이브러리, SynchronizationContext 를 쓰지 않는다
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    // 디자이너도 이 메서드를 쓴다
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // 팝업(콤보박스 목록, 툴팁)까지 Pretendard 로 그린다
            .With(new FontManagerOptions { DefaultFamilyName = "avares://StclMonitor/Assets/Fonts/Pretendard#Pretendard" })
            .LogToTrace();
}
