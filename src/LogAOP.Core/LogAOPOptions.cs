using System.Collections.Generic;

namespace LogAOP.Core
{
    public class LogAOPOptions
    {
        /// <summary>
        /// 是否啟用例外錯誤攔截與紀錄
        /// </summary>
        public bool EnableErrorLogging { get; set; } = true;

        /// <summary>
        /// 是否啟動效能卡頓/慢速請求紀錄
        /// </summary>
        public bool EnablePerformanceLogging { get; set; } = false;

        /// <summary>
        /// 判定為慢速請求的毫秒數門檻值 (預設 3000 ms)
        /// </summary>
        public int SlowExecutionThresholdMs { get; set; } = 3000;

        /// <summary>
        /// 自動屏蔽的關鍵字清單 (不分大小寫)
        /// </summary>
        public HashSet<string> SensitiveKeys { get; set; } = new HashSet<string>
        {
            "password", "pwd", "token", "secret", "authorization", "apikey", "creditcard", "cardno"
        };

        /// <summary>
        /// 參數紀錄的最大長度限制，防止 Log 過大 (預設 2000 0字元)
        /// </summary>
        public int ParameterMaxLength { get; set; } = 2000;

        /// <summary>
        /// 屏蔽時顯示的文字
        /// </summary>
        public string MaskText { get; set; } = "[MASKED]";

        /// <summary>
        /// 是否啟用根據關鍵字自動屏蔽功能
        /// </summary>
        public bool EnableAutoMasking { get; set; } = true;

        /// <summary>
        /// 是否啟用獨立檔案紀錄 (log.txt)
        /// </summary>
        public bool EnableFileLogging { get; set; } = false;

        /// <summary>
        /// Log 檔案存放路徑 (若啟用，檔名會自動加上日期後綴)
        /// </summary>
        public string? LogFilePath { get; set; }

        /// <summary>
        /// 需要攔截的命名空間清單 (例如: ["DGTExam.Controllers", "DGTExam.Services"])
        /// 若清單為空且啟動全域注入，則攔截所有方法 (不建議)
        /// </summary>
        public List<string> IncludeNamespaces { get; set; } = new List<string>();

        /// <summary>
        /// 強制排除的命名空間清單 (例如: ["DGTExam.Models", "DGTExam.Utility"])
        /// </summary>
        public List<string> ExcludeNamespaces { get; set; } = new List<string>();
    }
}
