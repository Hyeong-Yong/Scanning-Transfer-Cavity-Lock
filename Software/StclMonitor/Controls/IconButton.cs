using Avalonia;
using Avalonia.Controls;

namespace StclMonitor.Controls;

/// <summary>Phosphor 아이콘 글자 + 내용이 있는 버튼.</summary>
public class IconButton : Button
{
    public static readonly StyledProperty<string> IconTextProperty =
        AvaloniaProperty.Register<IconButton, string>(nameof(IconText));

    public string IconText
    {
        get => GetValue(IconTextProperty);
        set => SetValue(IconTextProperty, value);
    }
}

/// <summary>왼쪽 파란 아이콘 메뉴의 버튼. IsActive 면 밝게 표시.</summary>
public class NavButton : Button
{
    public static readonly StyledProperty<string> IconTextProperty =
        AvaloniaProperty.Register<NavButton, string>(nameof(IconText));

    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<NavButton, bool>(nameof(IsActive));

    public string IconText
    {
        get => GetValue(IconTextProperty);
        set => SetValue(IconTextProperty, value);
    }

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    static NavButton()
    {
        IsActiveProperty.Changed.AddClassHandler<NavButton>((b, e) => b.PseudoClasses.Set(":active", e.GetNewValue<bool>()));
    }
}
