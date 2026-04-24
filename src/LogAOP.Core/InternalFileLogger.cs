using System;
using System.IO;

namespace LogAOP.Core
{
    internal static class InternalFileLogger
    {
        private static readonly object _lock = new object();

        public static void WriteLog(string baseFilePath, string message)
        {
            if (string.IsNullOrWhiteSpace(baseFilePath)) return;

            try
            {
                var directory = Path.GetDirectoryName(baseFilePath);
                var fileName = Path.GetFileNameWithoutExtension(baseFilePath);
                var extension = Path.GetExtension(baseFilePath);

                // 自動建立資料夾
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 產生含日期的檔名 (例如: AOP_Errors_20240408.txt)
                var dateSuffix = DateTime.Now.ToString("yyyyMMdd");
                var actualFileName = $"{fileName}_{dateSuffix}{extension}";
                var actualFilePath = string.IsNullOrEmpty(directory) 
                    ? actualFileName 
                    : Path.Combine(directory, actualFileName);

                var logContent = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";

                lock (_lock)
                {
                    File.AppendAllText(actualFilePath, logContent);
                }
            }
            catch (Exception ex)
            {
                // 若檔案紀錄失敗，僅能在 Debug Mode 提示，不應崩潰主程式
                System.Diagnostics.Debug.WriteLine($"LogAOP File Logging Failed: {ex.Message}");
            }
        }
    }
}
