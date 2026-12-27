using SkiaSharp;

namespace StclMonitor.Views.Plots;

/// <summary>
/// ScottPlot 은 그래프 글자를 SkiaSharp 로 직접 그려서 Avalonia 의 글꼴(리소스)을 쓰지 못한다.
/// 그래서 실행 폴더에 같이 복사된 Pretendard 파일을 ScottPlot 에 등록해 화면과 같은 글꼴로 그린다.
/// 파일이 없으면 한글이 있는 시스템 글꼴을 골라 지정한다 (없으면 한글이 네모로 나온다).
/// </summary>
public static class PlotFonts
{
    // Windows, macOS, Linux 순
    private static readonly string[] Preferred =
        ["Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "NanumGothic", "나눔고딕"];

    private static string? _korean;

    /// <summary>한글이 들어 있는 글꼴 이름. 못 찾으면 ScottPlot 기본 글꼴.</summary>
    public static string Korean => _korean ??= Find();

    private const string Bundled = "Pretendard";

    private static string Find()
    {
        if (RegisterBundled())
            return Bundled;

        var mgr = SKFontManager.Default;
        var installed = new HashSet<string>(mgr.FontFamilies, StringComparer.OrdinalIgnoreCase);
        foreach (var name in Preferred)
            if (installed.Contains(name) && HasHangul(mgr, name))
                return name;

        // 목록에 없으면 '한' 을 그릴 수 있는 글꼴을 시스템에 묻는다
        using var tf = mgr.MatchCharacter('한');
        if (tf != null && !string.IsNullOrEmpty(tf.FamilyName))
            return tf.FamilyName;

        return ScottPlot.Fonts.Default;
    }

    // 실행 폴더의 Assets/Fonts/Pretendard/*.otf 를 ScottPlot 에 등록한다
    private static bool RegisterBundled()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Pretendard");
        var regular = Path.Combine(dir, "Pretendard-Regular.otf");
        var bold = Path.Combine(dir, "Pretendard-Bold.otf");
        if (!File.Exists(regular) || !File.Exists(bold))
            return false;
        try
        {
            ScottPlot.Fonts.AddFontFile(Bundled, regular, bold: false, italic: false);
            ScottPlot.Fonts.AddFontFile(Bundled, bold, bold: true, italic: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasHangul(SKFontManager mgr, string family)
    {
        using var tf = mgr.MatchFamily(family);
        return tf != null && tf.ContainsGlyph('한');
    }

    /// <summary>그래프 전체(제목, 축, 범례)와 앞으로 더할 항목(피크 표시 등)의 글꼴을 정한다.</summary>
    public static void Apply(ScottPlot.Plot plot)
    {
        var name = Korean;
        plot.Font.Set(name);          // ScottPlot.Fonts.Default 도 바꾼다
        plot.Legend.FontName = name;
    }
}
