using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GameTranslator
{
    public class DictionaryService : IDisposable
    {
        private readonly Dictionary<string, DictEntry> _enCoreDict;
        private readonly Dictionary<string, DictEntry> _enFullDict;
        private readonly Dictionary<string, DictEntry> _enCacheDict;

        private readonly Dictionary<string, DictEntry> _jaCoreDict;
        private readonly Dictionary<string, DictEntry> _jaFullDict;
        private readonly Dictionary<string, DictEntry> _jaCacheDict;

        private readonly object _cacheLock = new object();
        private readonly object _fullLock = new object();
        private readonly string _enCachePath;
        private readonly string _jaCachePath;

        private readonly Timer _flushTimer;
        private bool _enCacheDirty;
        private bool _jaCacheDirty;
        private volatile bool _fullLoaded;

        public int CoreEntryCount
        {
            get
            {
                lock (_fullLock) { return _enCoreDict.Count + _enFullDict.Count; }
            }
        }

        public int JapaneseCoreEntryCount
        {
            get
            {
                lock (_fullLock) { return _jaCoreDict.Count + _jaFullDict.Count; }
            }
        }

        public int CachedEntryCount
        {
            get
            {
                lock (_cacheLock) { return _enCacheDict.Count + _jaCacheDict.Count; }
            }
        }

        public bool IsFullDictionaryLoaded { get { return _fullLoaded; } }

        public DictionaryService() : this(true) { }

        public DictionaryService(bool asyncLoadLargeDicts)
        {
            _enCoreDict = new Dictionary<string, DictEntry>(StringComparer.OrdinalIgnoreCase);
            _enFullDict = new Dictionary<string, DictEntry>(StringComparer.OrdinalIgnoreCase);
            _enCacheDict = new Dictionary<string, DictEntry>(StringComparer.OrdinalIgnoreCase);

            _jaCoreDict = new Dictionary<string, DictEntry>(StringComparer.Ordinal);
            _jaFullDict = new Dictionary<string, DictEntry>(StringComparer.Ordinal);
            _jaCacheDict = new Dictionary<string, DictEntry>(StringComparer.Ordinal);

            string dataDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            _enCachePath = Path.Combine(dataDir, "cache_words.json");
            _jaCachePath = Path.Combine(dataDir, "cache_words_ja.json");

            LoadDictionaryFile(Path.Combine(dataDir, "dict_core.json"), _enCoreDict, "离线RPG词库", "en");
            LoadDictionaryFile(_enCachePath, _enCacheDict, "本地缓存", "en");
            LoadDictionaryFile(Path.Combine(dataDir, "dict_ja_core.json"), _jaCoreDict, "离线日语词库", "ja");
            LoadDictionaryFile(_jaCachePath, _jaCacheDict, "本地日语缓存", "ja");

            // Debounced cache writer: batches disk writes every 2.5s instead of rewriting JSON on every single lookup
            _flushTimer = new Timer(delegate { FlushDirtyCaches(); }, null, Timeout.Infinite, Timeout.Infinite);

            string enTsv = Path.Combine(dataDir, "dict_en_full.tsv");
            string jaTsv = Path.Combine(dataDir, "dict_ja_full.tsv");

            if (asyncLoadLargeDicts)
            {
                Task.Run(delegate { LoadLargeTsvFiles(enTsv, jaTsv); });
            }
            else
            {
                LoadLargeTsvFiles(enTsv, jaTsv);
            }
        }

        private void LoadLargeTsvFiles(string enTsv, string jaTsv)
        {
            Dictionary<string, DictEntry> tmpEn = new Dictionary<string, DictEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, DictEntry> tmpJa = new Dictionary<string, DictEntry>(StringComparer.Ordinal);

            LoadTsvDictionary(enTsv, tmpEn, "离线大词库", "en");
            LoadTsvDictionary(jaTsv, tmpJa, "离线日语大词库", "ja");

            lock (_fullLock)
            {
                foreach (KeyValuePair<string, DictEntry> kv in tmpEn)
                {
                    if (!_enCoreDict.ContainsKey(kv.Key)) _enFullDict[kv.Key] = kv.Value;
                }
                foreach (KeyValuePair<string, DictEntry> kv in tmpJa)
                {
                    if (!_jaCoreDict.ContainsKey(kv.Key)) _jaFullDict[kv.Key] = kv.Value;
                }
            }
            _fullLoaded = true;
        }

        private static void LoadTsvDictionary(string path, Dictionary<string, DictEntry> target, string sourceLabel, string langCode)
        {
            if (!File.Exists(path)) return;
            try
            {
                using (StreamReader sr = new StreamReader(path, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (line.Length < 3) continue;
                        int tab1 = line.IndexOf('\t');
                        if (tab1 <= 0) continue;
                        int tab2 = line.IndexOf('\t', tab1 + 1);

                        string word = line.Substring(0, tab1).Trim();
                        string phonetic = "";
                        string meaning = "";

                        if (tab2 > tab1)
                        {
                            phonetic = line.Substring(tab1 + 1, tab2 - tab1 - 1).Trim();
                            meaning = line.Substring(tab2 + 1).Trim();
                        }
                        else
                        {
                            meaning = line.Substring(tab1 + 1).Trim();
                        }

                        if (string.IsNullOrEmpty(word) || string.IsNullOrEmpty(meaning)) continue;

                        DictEntry entry = new DictEntry();
                        entry.Word = word;
                        entry.Phonetic = phonetic;
                        entry.Meaning = meaning.Replace("\\n", "；");
                        entry.Source = sourceLabel;
                        entry.LanguageCode = langCode;
                        target[word] = entry;
                    }
                }
            }
            catch { }
        }

        private void LoadDictionaryFile(string path, Dictionary<string, DictEntry> target, string defaultSource, string langCode)
        {
            if (!File.Exists(path)) return;
            try
            {
                string json = File.ReadAllText(path);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 16 * 1024 * 1024;
                Dictionary<string, object> raw = serializer.Deserialize<Dictionary<string, object>>(json);
                if (raw == null) return;

                foreach (KeyValuePair<string, object> kv in raw)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value == null) continue;

                    DictEntry entry = new DictEntry();
                    entry.Word = kv.Key;
                    entry.Source = defaultSource;
                    entry.LanguageCode = langCode;

                    string simple = kv.Value as string;
                    if (simple != null) entry.Meaning = simple;
                    else
                    {
                        Dictionary<string, object> obj = kv.Value as Dictionary<string, object>;
                        if (obj != null)
                        {
                            entry.Phonetic = GetString(obj, "p");
                            entry.Meaning = GetString(obj, "m");
                            string src = GetString(obj, "s");
                            if (!string.IsNullOrEmpty(src)) entry.Source = src;
                        }
                    }

                    if (!string.IsNullOrEmpty(entry.Meaning)) target[kv.Key] = entry;
                }
            }
            catch { }
        }

        private static string GetString(Dictionary<string, object> obj, string key)
        {
            object val;
            return (obj.TryGetValue(key, out val) && val != null) ? val.ToString() : "";
        }

        public bool HasLocalEntry(string word, string langCode)
        {
            if (string.IsNullOrWhiteSpace(word)) return false;
            return TryExactLookup(word.Trim(), langCode) != null;
        }

        /// <summary>
        /// Checks whether a Japanese surface form exists directly OR deinflects to a known dictionary entry.
        /// Enables flexible hover selection of conjugated verbs/adjectives like 調べていました / 美しかった!
        /// </summary>
        public bool HasLocalOrDeinflectedJaEntry(string surfaceWord)
        {
            if (string.IsNullOrWhiteSpace(surfaceWord)) return false;
            string clean = surfaceWord.Trim();
            if (TryExactLookup(clean, "ja") != null) return true;
            if (clean.Length < 2) return false;

            List<DeinflectCandidate> candidates = JapaneseDeinflector.Deinflect(clean);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (TryExactLookup(candidates[i].Term, "ja") != null) return true;
            }
            return false;
        }

        public DictEntry LookupLocal(string rawWord)
        {
            return LookupLocal(rawWord, "en");
        }

        public DictEntry LookupLocal(string rawWord, string langCode)
        {
            bool isJa = string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase);
            string word = isJa ? OcrService.CleanJapaneseWord(rawWord) : OcrService.CleanLookupWord(rawWord);
            if (string.IsNullOrEmpty(word)) return null;

            DictEntry exact = TryExactLookup(word, isJa ? "ja" : "en");
            if (exact != null) return CloneWithDisplayWord(exact, word);

            if (isJa)
            {
                // Yomitan-style recursive Japanese verb/adjective deinflection!
                List<DeinflectCandidate> candidates = JapaneseDeinflector.Deinflect(word);
                for (int i = 0; i < candidates.Count; i++)
                {
                    DictEntry hit = TryExactLookup(candidates[i].Term, "ja");
                    if (hit != null)
                    {
                        DictEntry copy = CloneWithDisplayWord(hit, word);
                        copy.Meaning = string.Format("{0}（原型：{1} · {2}）", copy.Meaning, candidates[i].Term, candidates[i].Reason);
                        return copy;
                    }
                }
            }
            else
            {
                List<string> candidates = GenerateLemmas(word.ToLowerInvariant());
                for (int i = 0; i < candidates.Count; i++)
                {
                    DictEntry lemmaHit = TryExactLookup(candidates[i], "en");
                    if (lemmaHit != null)
                    {
                        DictEntry copy = CloneWithDisplayWord(lemmaHit, word);
                        copy.Meaning = string.Format("{0}（原形：{1}）", copy.Meaning, candidates[i]);
                        return copy;
                    }
                }
            }

            return null;
        }

        private DictEntry TryExactLookup(string word, string langCode)
        {
            bool isJa = string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase);
            DictEntry found;

            Dictionary<string, DictEntry> core = isJa ? _jaCoreDict : _enCoreDict;
            if (core.TryGetValue(word, out found)) return found;

            lock (_fullLock)
            {
                Dictionary<string, DictEntry> full = isJa ? _jaFullDict : _enFullDict;
                if (full.TryGetValue(word, out found)) return found;
            }

            lock (_cacheLock)
            {
                Dictionary<string, DictEntry> cache = isJa ? _jaCacheDict : _enCacheDict;
                if (cache.TryGetValue(word, out found)) return found;
            }
            return null;
        }

        private static DictEntry CloneWithDisplayWord(DictEntry source, string displayWord)
        {
            DictEntry copy = new DictEntry();
            copy.Word = displayWord;
            copy.Phonetic = source.Phonetic;
            copy.Meaning = source.Meaning;
            copy.Source = source.Source;
            copy.LanguageCode = source.LanguageCode;
            return copy;
        }

        public void SaveToCache(DictEntry entry, string langCode)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Word) || string.IsNullOrWhiteSpace(entry.Meaning)) return;

            bool isJa = string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase);
            string key = isJa ? entry.Word.Trim() : entry.Word.Trim().ToLowerInvariant();

            DictEntry stored = new DictEntry();
            stored.Word = key;
            stored.Phonetic = entry.Phonetic ?? "";
            stored.Meaning = entry.Meaning.Trim();
            stored.Source = isJa ? "本地日语缓存" : "本地缓存";
            stored.LanguageCode = isJa ? "ja" : "en";

            lock (_cacheLock)
            {
                if (isJa)
                {
                    _jaCacheDict[key] = stored;
                    _jaCacheDirty = true;
                }
                else
                {
                    _enCacheDict[key] = stored;
                    _enCacheDirty = true;
                }
            }

            // Debounce disk flush by 2.5 seconds
            try { _flushTimer.Change(2500, Timeout.Infinite); } catch { }
        }

        public void FlushDirtyCaches()
        {
            Dictionary<string, DictEntry> enSnap = null;
            Dictionary<string, DictEntry> jaSnap = null;

            lock (_cacheLock)
            {
                if (_enCacheDirty)
                {
                    enSnap = new Dictionary<string, DictEntry>(_enCacheDict, StringComparer.OrdinalIgnoreCase);
                    _enCacheDirty = false;
                }
                if (_jaCacheDirty)
                {
                    jaSnap = new Dictionary<string, DictEntry>(_jaCacheDict, StringComparer.Ordinal);
                    _jaCacheDirty = false;
                }
            }

            if (enSnap != null) PersistCache(enSnap, _enCachePath);
            if (jaSnap != null) PersistCache(jaSnap, _jaCachePath);
        }

        private static void PersistCache(Dictionary<string, DictEntry> dict, string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                Dictionary<string, object> export = new Dictionary<string, object>();
                foreach (KeyValuePair<string, DictEntry> kv in dict)
                {
                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["p"] = kv.Value.Phonetic ?? "";
                    item["m"] = kv.Value.Meaning ?? "";
                    export[kv.Key] = item;
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 16 * 1024 * 1024;
                File.WriteAllText(path, serializer.Serialize(export));
            }
            catch { }
        }

        public static List<string> GenerateLemmas(string w)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(w) || w.Length < 4) return list;

            if (w.EndsWith("ies") && w.Length > 4) list.Add(w.Substring(0, w.Length - 3) + "y");
            if (w.EndsWith("ves") && w.Length > 4)
            {
                list.Add(w.Substring(0, w.Length - 3) + "f");
                list.Add(w.Substring(0, w.Length - 3) + "fe");
            }
            if (w.EndsWith("es") && w.Length > 3) list.Add(w.Substring(0, w.Length - 2));
            if (w.EndsWith("s") && !w.EndsWith("ss") && w.Length > 3) list.Add(w.Substring(0, w.Length - 1));
            if (w.EndsWith("ied") && w.Length > 4) list.Add(w.Substring(0, w.Length - 3) + "y");
            if (w.EndsWith("ed") && w.Length > 4)
            {
                string stem = w.Substring(0, w.Length - 2);
                list.Add(stem);
                list.Add(stem + "e");
                if (stem.Length >= 3 && stem[stem.Length - 1] == stem[stem.Length - 2])
                    list.Add(stem.Substring(0, stem.Length - 1));
            }
            if (w.EndsWith("ing") && w.Length > 5)
            {
                string stem = w.Substring(0, w.Length - 3);
                list.Add(stem);
                list.Add(stem + "e");
                if (stem.Length >= 3 && stem[stem.Length - 1] == stem[stem.Length - 2])
                    list.Add(stem.Substring(0, stem.Length - 1));
            }
            if (w.EndsWith("ly") && w.Length > 4)
            {
                list.Add(w.Substring(0, w.Length - 2));
                if (w.EndsWith("ily") && w.Length > 5) list.Add(w.Substring(0, w.Length - 3) + "y");
            }
            if (w.EndsWith("er") && w.Length > 4)
            {
                list.Add(w.Substring(0, w.Length - 2));
                list.Add(w.Substring(0, w.Length - 1));
            }
            if (w.EndsWith("est") && w.Length > 5)
            {
                list.Add(w.Substring(0, w.Length - 3));
                list.Add(w.Substring(0, w.Length - 2));
            }
            if (w.EndsWith("eth") && w.Length > 5)
            {
                list.Add(w.Substring(0, w.Length - 3));
                list.Add(w.Substring(0, w.Length - 2));
            }

            return list;
        }

        public void Dispose()
        {
            try { _flushTimer.Dispose(); } catch { }
            FlushDirtyCaches();
        }
    }
}
