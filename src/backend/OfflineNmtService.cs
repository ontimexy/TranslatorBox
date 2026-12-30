using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GameTranslator
{
    /// <summary>
    /// Manages the lightweight pure-CPU offline neural translation worker (offline_nmt/nmt_server.mjs).
    /// Runs on standard Windows CPUs without requiring a dedicated GPU or Ollama.
    /// </summary>
    public class OfflineNmtService : IDisposable
    {
        private const int Port = 18765;
        private readonly string _baseUrl = "http://127.0.0.1:18765";
        private readonly HttpClient _http;
        private readonly SemaphoreSlim _startLock = new SemaphoreSlim(1, 1);

        private Process _workerProc;
        private bool _disposed;

        public OfflineNmtService()
        {
            _http = new HttpClient();
            _http.Timeout = TimeSpan.FromSeconds(45);
        }

        public static string GetNmtDirectory()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "offline_nmt");
        }

        public static string GetServerScriptPath()
        {
            return Path.Combine(GetNmtDirectory(), "nmt_server.mjs");
        }

        public static string FindNodeExecutable()
        {
            string localNode = Path.Combine(GetNmtDirectory(), "node.exe");
            if (File.Exists(localNode)) return localNode;

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            string[] dirs = pathEnv.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < dirs.Length; i++)
            {
                try
                {
                    string candidate = Path.Combine(dirs[i].Trim(), "node.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return "";
        }

        public static bool IsRuntimeAvailable()
        {
            string script = GetServerScriptPath();
            string modules = Path.Combine(GetNmtDirectory(), "node_modules", "@huggingface", "transformers");
            string node = FindNodeExecutable();
            return File.Exists(script) && Directory.Exists(modules) && !string.IsNullOrEmpty(node);
        }

        public static bool AreModelsCached(out bool enCached, out bool jaCached)
        {
            string modelsDir = Path.Combine(GetNmtDirectory(), "models", "Xenova");
            enCached = HasOnnxFiles(Path.Combine(modelsDir, "opus-mt-en-zh", "onnx"));
            jaCached = enCached && HasOnnxFiles(Path.Combine(modelsDir, "opus-mt-ja-en", "onnx"));
            return enCached;
        }

        private static bool HasOnnxFiles(string dir)
        {
            if (!Directory.Exists(dir)) return false;
            try
            {
                string[] files = Directory.GetFiles(dir, "*.onnx");
                return files != null && files.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public string GetStatusSummary()
        {
            if (!IsRuntimeAvailable())
            {
                return "未安装离线整句包（可选扩展）";
            }
            bool enOk, jaOk;
            AreModelsCached(out enOk, out jaOk);
            if (enOk && jaOk) return "已就绪（纯CPU离线：英→中 & 日→中）";
            if (enOk) return "英文已就绪（日文模型首次使用时自动缓存）";
            return "运行库已就绪（首次使用自动下载约 140MB 模型）";
        }

        public async Task<bool> EnsureServerRunningAsync()
        {
            if (!IsRuntimeAvailable()) return false;
            if (await PingHealthAsync().ConfigureAwait(false)) return true;

            await _startLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (await PingHealthAsync().ConfigureAwait(false)) return true;

                string nodeExe = FindNodeExecutable();
                string scriptPath = GetServerScriptPath();
                if (string.IsNullOrEmpty(nodeExe) || !File.Exists(scriptPath)) return false;

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = nodeExe;
                psi.Arguments = "\"" + scriptPath + "\"";
                psi.WorkingDirectory = GetNmtDirectory();
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                _workerProc = Process.Start(psi);

                // Wait up to 8 seconds for local HTTP worker to bind
                for (int i = 0; i < 40; i++)
                {
                    await Task.Delay(200).ConfigureAwait(false);
                    if (await PingHealthAsync().ConfigureAwait(false))
                    {
                        return true;
                    }
                    if (_workerProc != null && _workerProc.HasExited)
                    {
                        return false;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                _startLock.Release();
            }
        }

        private async Task<bool> PingHealthAsync()
        {
            try
            {
                using (HttpClient ping = new HttpClient())
                {
                    ping.Timeout = TimeSpan.FromMilliseconds(900);
                    using (HttpResponseMessage resp = await ping.GetAsync(_baseUrl + "/health").ConfigureAwait(false))
                    {
                        return resp.IsSuccessStatusCode;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public async Task<TranslationResult> TranslateOfflineAsync(string text, string sourceLang, string targetLang)
        {
            string src = AppConfig.NormalizeLang(sourceLang, "en");
            string tgt = AppConfig.NormalizeLang(targetLang, "zh");

            TranslationResult res = new TranslationResult();
            res.OriginalText = text ?? "";
            res.SourceLanguage = src;
            res.TargetLanguage = tgt;
            res.EngineName = "纯CPU离线模型";

            if (!IsRuntimeAvailable())
            {
                res.Success = false;
                res.ErrorMessage = "当前未安装纯 CPU 离线整句翻译包（offline_nmt）。你仍可使用离线大词库查词，或切换为免费在线翻译。";
                return res;
            }

            bool ready = await EnsureServerRunningAsync().ConfigureAwait(false);
            if (!ready)
            {
                res.Success = false;
                res.ErrorMessage = "启动本地离线翻译引擎失败，请确认 offline_nmt 目录完整。";
                return res;
            }

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> payloadObj = new Dictionary<string, object>();
                payloadObj["text"] = text;
                payloadObj["sourceLang"] = src;
                payloadObj["targetLang"] = tgt;
                string payload = ser.Serialize(payloadObj);

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/translate"))
                {
                    req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                    using (HttpResponseMessage resp = await _http.SendAsync(req).ConfigureAwait(false))
                    {
                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(body);
                        bool ok = root != null && root.ContainsKey("ok") && Convert.ToBoolean(root["ok"]);
                        if (ok && root.ContainsKey("translated") && root["translated"] != null)
                        {
                            res.Success = true;
                            res.TranslatedText = root["translated"].ToString().Trim();
                            if (root.ContainsKey("engine") && root["engine"] != null)
                            {
                                res.EngineName = root["engine"].ToString();
                            }
                            return res;
                        }

                        res.Success = false;
                        res.ErrorMessage = (root != null && root.ContainsKey("error") && root["error"] != null)
                            ? ("离线模型错误：" + root["error"].ToString())
                            : "离线模型未返回译文。";
                        return res;
                    }
                }
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.ErrorMessage = "调用本地离线模型超时或失败：" + ex.Message;
                return res;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                if (_workerProc != null && !_workerProc.HasExited)
                {
                    _workerProc.Kill();
                }
            }
            catch { }

            try { _http.Dispose(); } catch { }
            try { _startLock.Dispose(); } catch { }
        }
    }
}
