using System.Diagnostics;
using System.Xml.Linq;

namespace OCTOVT_ETHERNET_IEC61850.Utility
{
    /// <summary>
    /// App.config 의 appSettings 를 읽는 최소 헬퍼.
    /// System.Configuration.ConfigurationManager 패키지를 추가하지 않기 위해
    /// 출력 폴더의 *.dll.config 를 직접 파싱한다. 값은 한 번만 읽고 캐시한다.
    /// </summary>
    internal static class AppSettings
    {
        private const string DefaultConfigFileName = "OCTOVT_ETHERNET_IEC61850.dll.config";

        private static readonly object Sync = new object();
        private static Dictionary<string, string>? _cache;

        /// <summary>실제로 값을 읽어 온 파일. 저장할 때 같은 파일에 되쓴다.</summary>
        private static string? _resolvedPath;

        public static string Get(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key)) return fallback;

            var settings = Load();
            if (settings.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();

            return fallback;
        }

        private static Dictionary<string, string> Load()
        {
            lock (Sync)
            {
                if (_cache != null) return _cache;

                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (string? candidate in EnumerateConfigPaths())
                {
                    if (string.IsNullOrWhiteSpace(candidate)) continue;

                    try
                    {
                        if (!File.Exists(candidate)) continue;

                        var doc = XDocument.Load(candidate);
                        var appSettings = doc.Root?.Element("appSettings");
                        if (appSettings == null) continue;

                        foreach (var add in appSettings.Elements("add"))
                        {
                            string? k = (string?)add.Attribute("key");
                            string? v = (string?)add.Attribute("value");

                            // 키가 중복이면 '첫 번째'를 채택한다. TrySave 도 첫 번째 노드를 갱신하므로
                            // 규칙이 어긋나면 저장은 성공했다는데 다음 실행에 옛 값이 살아나는 일이 생긴다.
                            if (!string.IsNullOrWhiteSpace(k) && v != null && !map.ContainsKey(k!)) map[k!] = v;
                        }

                        if (map.Count > 0) { _resolvedPath = candidate; break; }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[AppSettings] {candidate}: {ex.Message}");
                    }
                }

                _cache = map;
                return _cache;
            }
        }

        /// <summary>
        /// appSettings 항목을 만들거나 갱신해서 설정 파일에 되쓴다.
        /// 다른 키(SvInterfaceName 등)는 그대로 보존한다.
        /// </summary>
        public static bool TrySave(IReadOnlyDictionary<string, string> values, out string error)
        {
            error = string.Empty;
            if (values == null || values.Count == 0) return true;

            lock (Sync)
            {
                Load();   // _resolvedPath 를 확정시킨다

                string path = _resolvedPath
                    ?? EnumerateConfigPaths().FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p))
                    ?? Path.Combine(AppContext.BaseDirectory, DefaultConfigFileName);

                string tempPath = path + ".tmp";

                try
                {
                    XDocument doc = File.Exists(path)
                        ? XDocument.Load(path)
                        : new XDocument(new XElement("configuration"));

                    XElement root = doc.Root ?? new XElement("configuration");
                    if (doc.Root == null) doc.Add(root);

                    XElement? appSettings = root.Element("appSettings");
                    if (appSettings == null)
                    {
                        appSettings = new XElement("appSettings");
                        root.Add(appSettings);
                    }

                    foreach (var kv in values)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Key)) continue;

                        var nodes = appSettings.Elements("add").Where(x =>
                            string.Equals((string?)x.Attribute("key"), kv.Key, StringComparison.OrdinalIgnoreCase)).ToList();

                        if (nodes.Count == 0)
                        {
                            appSettings.Add(new XElement("add", new XAttribute("key", kv.Key), new XAttribute("value", kv.Value)));
                        }
                        else
                        {
                            // 첫 항목만 갱신하고 나머지 중복은 제거한다.
                            // 남겨 두면 읽기/쓰기가 서로 다른 노드를 보게 되어 값이 되돌아간다.
                            nodes[0].SetAttributeValue("value", kv.Value);
                            for (int i = 1; i < nodes.Count; i++) nodes[i].Remove();
                        }
                    }

                    // 임시 파일에 먼저 쓰고 원자적으로 교체한다.
                    // File.Copy 는 대상 파일을 제자리에서 잘라내며 쓰기 때문에 도중에 죽으면
                    // 반쯤 깨진 설정 파일이 남는다. Move(overwrite) 는 그 창을 없앤다.
                    doc.Save(tempPath);
                    File.Move(tempPath, path, overwrite: true);

                    _resolvedPath = path;
                    _cache = null;   // 다음 Get 에서 다시 읽는다
                    return true;
                }
                catch (Exception ex)
                {
                    error = $"{ex.Message} ({path})";
                    Debug.WriteLine($"[AppSettings] save failed: {ex}");
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* 무시 */ }
                    return false;
                }
            }
        }

        private static IEnumerable<string?> EnumerateConfigPaths()
        {
            string baseDir = AppContext.BaseDirectory;

            // .NET(Core) 에는 AppDomainSetup.ConfigurationFile 이 없다.
            // 호스트가 넘겨 준 값이 있으면 그것을 먼저 쓴다.
            yield return AppContext.GetData("APP_CONFIG_FILE") as string;

            string? exeName = null;
            try { exeName = Path.GetFileNameWithoutExtension(Environment.ProcessPath); }
            catch (Exception ex) { Debug.WriteLine($"[AppSettings] ProcessPath: {ex.Message}"); }

            if (!string.IsNullOrWhiteSpace(exeName))
            {
                yield return Path.Combine(baseDir, exeName + ".dll.config");
                yield return Path.Combine(baseDir, exeName + ".exe.config");
            }

            yield return Path.Combine(baseDir, DefaultConfigFileName);
            yield return Path.Combine(baseDir, "App.config");
        }
    }
}
