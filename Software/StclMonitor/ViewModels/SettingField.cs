using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StclMonitor.Protocol;

namespace StclMonitor.ViewModels;

/// <summary>
/// 설정 한 줄: 편집 칸과 보드가 지금 쓰는 값. 칸은 글자 그대로 들고 있다가 보낼 때 해석한다.
/// 숫자 속성에 바로 묶으면 잘못 쓴 글자는 무시되고 예전 값이 보드로 나가기 때문이다.
/// </summary>
public sealed partial class SettingField(string label, Func<StclStatus, string> read, string text = "") : ObservableObject
{
    public string Label { get; } = label;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    private string _text = text;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    [NotifyCanExecuteChangedFor(nameof(PullCommand))]
    private string _boardText = "-";

    [ObservableProperty] private bool _hasError;

    /// <summary>칸의 값이 보드와 다르다 (아직 보내지 않았다).</summary>
    public bool IsChanged => BoardText != "-" && !SameNumber(Text, BoardText);

    partial void OnTextChanged(string value) => HasError = false;

    /// <summary>
    /// 보드 값을 보여 준다. 손대지 않은 칸은 따라간다. 그러지 않으면 기준을 새로 잡은 뒤
    /// 칸에 남은 옛 기준을 실수로 되돌려 보내게 된다.
    /// </summary>
    public void ShowBoard(StclStatus? status)
    {
        bool follow = BoardText != "-" && !IsChanged && !HasError;
        BoardText = status == null ? "-" : read(status);
        if (follow && status != null) Text = BoardText;
    }

    private bool CanPull() => BoardText != "-";

    [RelayCommand(CanExecute = nameof(CanPull))]
    private void Pull() => Text = BoardText;

    public float ReadFloat(float min = float.MinValue, float max = float.MaxValue)
    {
        // 소수점은 항상 '.' 이다. ',' 를 받아 주면 0,5 가 5 로 읽히는 PC 가 있다
        if (float.TryParse(Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            && float.IsFinite(v) && v >= min && v <= max)
            return v;
        throw Invalid(min == float.MinValue ? "숫자(예: -0.6)" : $"{Format(min)} ~ {Format(max)}");
    }

    public uint ReadUInt(uint min, uint max)
    {
        if (uint.TryParse(Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max)
            return v;
        throw Invalid($"{min} ~ {max} 의 정수");
    }

    public FieldException Invalid(string expected)
    {
        HasError = true;
        return new FieldException($"{Label} '{Text.Trim()}' 을(를) 쓸 수 없다. {expected}이어야 한다");
    }

    /// <summary>다시 읽어도 같은 float 이 되는 가장 짧은 글자. 자릿수를 자르면 작은 이득이 0 이 된다.</summary>
    public static string Format(float v) => v.ToString(CultureInfo.InvariantCulture);

    public static string Format(uint v) => v.ToString(CultureInfo.InvariantCulture);

    private static bool SameNumber(string a, string b)
        => float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
           && float.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
           && x.Equals(y);
}

/// <summary>편집 칸의 값이 잘못됐다. 보드로 아무것도 보내지 않는다.</summary>
public sealed class FieldException(string message) : Exception(message);
