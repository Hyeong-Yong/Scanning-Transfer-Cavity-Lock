using Avalonia.Controls;
using Avalonia.Controls.Templates;
using StclMonitor.ViewModels.Pages;

namespace StclMonitor;

/// <summary>XxxPageViewModel → XxxPageView (같은 이름 규칙).</summary>
public class ViewLocator : IDataTemplate
{
    public Control? Build(object? data)
    {
        if (data is null)
            return null;

        var viewName = data.GetType().FullName!.Replace("ViewModel", "View", StringComparison.InvariantCulture);
        var type = Type.GetType(viewName);

        if (type is null)
            return new TextBlock { Text = "화면을 찾지 못했다: " + viewName };

        var control = (Control)Activator.CreateInstance(type)!;
        control.DataContext = data;
        return control;
    }

    public bool Match(object? data) => data is PageViewModel;
}
