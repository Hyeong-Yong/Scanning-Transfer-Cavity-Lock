using System.Diagnostics;
using System.Globalization;
using System.Xml.Linq;

namespace StclMonitor.Utility
{
    /// <summary>
    /// Minimal reader/writer for the <c>appSettings</c> section of App.config.
    /// Parses the deployed <c>*.dll.config</c> directly instead of taking a dependency
    /// on System.Configuration.ConfigurationManager. Values are read once and cached.
    /// </summary>
    internal static class AppSettings
    {
        /// <summary>Last-resort file name when the process path cannot be read.</summary>
        private const string DefaultConfigFileName = "Scanning Transfer Cavity Lock Monitor.dll.config";

        private static readonly object Sync = new object();
        private static Dictionary<string, string>? _cache;

        /// <summary>The file the values actually came from; saves go back to the same one.</summary>
        private static string? _resolvedPath;

        public static string Get(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return fallback;
            }

            Dictionary<string, string> settings = Load();
            if (settings.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }

            return fallback;
        }

        /// <summary>
        /// Integer variant. A malformed or out-of-range value falls back rather than
        /// throwing: a hand-edited config file must never stop the app from starting.
        /// </summary>
        public static int GetInt(string key, int fallback, int min, int max)
        {
            string raw = Get(key, string.Empty);
            if (raw.Length == 0)
            {
                return fallback;
            }

            int parsed;
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                Debug.WriteLine("[AppSettings] " + key + ": not an integer (" + raw + ")");
                return fallback;
            }

            if (parsed < min || parsed > max)
            {
                Debug.WriteLine("[AppSettings] " + key + ": " + parsed + " outside " + min + ".." + max);
                return fallback;
            }

            return parsed;
        }

        /// <summary>The config file in use, for display. Empty when none was found.</summary>
        public static string ResolvedPath
        {
            get
            {
                lock (Sync)
                {
                    Load();
                    return _resolvedPath ?? string.Empty;
                }
            }
        }

        private static Dictionary<string, string> Load()
        {
            lock (Sync)
            {
                if (_cache != null)
                {
                    return _cache;
                }

                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (string? candidate in EnumerateConfigPaths())
                {
                    if (string.IsNullOrWhiteSpace(candidate))
                    {
                        continue;
                    }

                    try
                    {
                        if (!File.Exists(candidate))
                        {
                            continue;
                        }

                        XDocument doc = XDocument.Load(candidate);
                        XElement? appSettings = doc.Root?.Element("appSettings");
                        if (appSettings == null)
                        {
                            continue;
                        }

                        foreach (XElement add in appSettings.Elements("add"))
                        {
                            string? k = (string?)add.Attribute("key");
                            string? v = (string?)add.Attribute("value");

                            // On a duplicate key the FIRST node wins. TrySave also updates the
                            // first node, so a different rule here would make a save look
                            // successful while the old value came back on the next start.
                            if (!string.IsNullOrWhiteSpace(k) && v != null && !map.ContainsKey(k))
                            {
                                map[k] = v;
                            }
                        }

                        if (map.Count > 0)
                        {
                            _resolvedPath = candidate;
                            break;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("[AppSettings] " + candidate + ": " + ex.Message);
                    }
                }

                _cache = map;
                return _cache;
            }
        }

        /// <summary>
        /// Creates or updates appSettings entries and writes the file back, leaving every
        /// other key untouched.
        /// </summary>
        public static bool TrySave(IReadOnlyDictionary<string, string> values, out string error)
        {
            error = string.Empty;
            if (values == null || values.Count == 0)
            {
                return true;
            }

            lock (Sync)
            {
                Load();     // settles _resolvedPath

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
                    if (doc.Root == null)
                    {
                        doc.Add(root);
                    }

                    XElement? appSettings = root.Element("appSettings");
                    if (appSettings == null)
                    {
                        appSettings = new XElement("appSettings");
                        root.Add(appSettings);
                    }

                    foreach (KeyValuePair<string, string> kv in values)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Key))
                        {
                            continue;
                        }

                        List<XElement> nodes = appSettings.Elements("add").Where(x =>
                            string.Equals((string?)x.Attribute("key"), kv.Key,
                                          StringComparison.OrdinalIgnoreCase)).ToList();

                        if (nodes.Count == 0)
                        {
                            appSettings.Add(new XElement("add",
                                new XAttribute("key", kv.Key),
                                new XAttribute("value", kv.Value)));
                        }
                        else
                        {
                            // Update the first node and drop the duplicates: leaving them in
                            // makes read and write look at different nodes.
                            nodes[0].SetAttributeValue("value", kv.Value);
                            for (int i = 1; i < nodes.Count; i++)
                            {
                                nodes[i].Remove();
                            }
                        }
                    }

                    // Write a temp file and swap it in. Writing in place truncates the target
                    // first, so a crash mid-write would leave half a config behind.
                    doc.Save(tempPath);
                    File.Move(tempPath, path, true);

                    _resolvedPath = path;
                    _cache = null;      // next Get re-reads
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message + " (" + path + ")";
                    Debug.WriteLine("[AppSettings] save failed: " + ex);
                    try
                    {
                        if (File.Exists(tempPath))
                        {
                            File.Delete(tempPath);
                        }
                    }
                    catch (Exception cleanup)
                    {
                        Debug.WriteLine("[AppSettings] temp cleanup: " + cleanup.Message);
                    }
                    return false;
                }
            }
        }

        private static IEnumerable<string?> EnumerateConfigPaths()
        {
            string baseDir = AppContext.BaseDirectory;

            // .NET (Core) has no AppDomainSetup.ConfigurationFile; if the host handed a
            // path down, prefer it.
            yield return AppContext.GetData("APP_CONFIG_FILE") as string;

            string? exeName = null;
            try
            {
                exeName = Path.GetFileNameWithoutExtension(Environment.ProcessPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[AppSettings] ProcessPath: " + ex.Message);
            }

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
