using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Diagnostics;
using AspectInjector.Broker;
using LogAOP.Core.Attributes;
using LogAOP.Core.Sinks;
using Microsoft.Extensions.Logging;

namespace LogAOP.Core.Aspects
{
    /// <summary>
    /// LogAOP 核心攔截器，採用 Around Advice 攔截所有標記或命名空間白名單內的方法。
    /// 負責例外捕捉、效能計時、敏感資料屏蔽、CorrelationId 追蹤，以及驅動所有 <see cref="ILogAOPSink"/>。
    /// </summary>
    [Aspect(Scope.Global)]
    public class ErrorLogAspect
    {
        // -------------------------------------------------------------------------
        // Issue #4：靜態快取 WrapTaskGeneric 的 MethodInfo，避免每次攔截都重新反射
        // -------------------------------------------------------------------------

        /// <summary>未泛型化的 WrapTaskGeneric MethodInfo，用於後續 MakeGenericMethod。</summary>
        private static readonly MethodInfo _wrapTaskGenericDef =
            typeof(ErrorLogAspect)
                .GetMethod(nameof(WrapTaskGeneric), BindingFlags.NonPublic | BindingFlags.Instance)!;

        /// <summary>按 Type 快取已泛型化的 MethodInfo，避免重複 MakeGenericMethod。</summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, MethodInfo>
            _genericMethodCache = new System.Collections.Concurrent.ConcurrentDictionary<Type, MethodInfo>();

        /// <summary>
        /// 取得對應指定結果型別的 WrapTaskGeneric MethodInfo（快取版）。
        /// </summary>
        /// <param name="resultType">Task 的泛型結果型別。</param>
        /// <returns>已泛型化且快取的 <see cref="MethodInfo"/>。</returns>
        private MethodInfo GetWrapTaskGenericMethod(Type resultType) =>
            _genericMethodCache.GetOrAdd(resultType, t => _wrapTaskGenericDef.MakeGenericMethod(t));

        // -------------------------------------------------------------------------
        // Around Advice 主入口
        // -------------------------------------------------------------------------

        /// <summary>
        /// Around Advice 主入口，由 AspectInjector 在編譯期注入至每個目標方法。
        /// 攔截優先順序：命名空間黑名單 → 白名單 → [ErrorLog] Attribute 強制攔截。
        /// </summary>
        /// <param name="target">目標方法的執行委派。</param>
        /// <param name="args">傳入目標方法的參數陣列。</param>
        /// <param name="method">目標方法的反射元資料。</param>
        /// <param name="triggers">掛載在目標方法上的 Attribute 陣列。</param>
        /// <returns>目標方法的回傳值（包裝後的非同步 Task 或同步物件）。</returns>
        [Advice(Kind.Around, Targets = Target.Method)]
        public object Handle(
            [Argument(Source.Target)] Func<object[], object> target,
            [Argument(Source.Arguments)] object[] args,
            [Argument(Source.Metadata)] MethodBase method,
            [Argument(Source.Triggers)] Attribute[] triggers)
        {
            var attribute = triggers.OfType<ErrorLogAttribute>().FirstOrDefault();
            var options = LogAOPConfig.Options;

            // 命名空間過濾：不符合則直接放行，不計時、不記 Log
            if (!ShallIntercept(method, options, attribute != null))
                return target(args);

            // 即使無 Attribute（全域注入），也補上預設值
            if (attribute == null) attribute = new ErrorLogAttribute();

            // Issue #3：Stopwatch 只在啟用效能監控時建立；CheckPerformance 加 IsRunning guard 防重複停止
            var sw = options.EnablePerformanceLogging ? Stopwatch.StartNew() : null;

            try
            {
                var result = target(args);

                if (result == null)
                {
                    CheckPerformance(sw, options, method, args, attribute);
                    return null!;
                }

                var type = result.GetType();

                // 1. 處理 Task 或 Task<T>（含繼承自 Task<T> 的 AsyncStateMachineBox）
                if (result is Task task)
                {
                    var resultType = GetTaskResultType(type)
                        ?? (method is MethodInfo mi ? GetTaskResultType(mi.ReturnType) : null);

                    if (resultType != null)
                    {
                        try
                        {
                            // Issue #4：使用快取的 MethodInfo，不再每次重新反射
                            return GetWrapTaskGenericMethod(resultType)
                                .Invoke(this, new object?[] { task, method, args, attribute, sw, options })!;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[ErrorLogAspect] WrapTaskGeneric failed: {ex.Message}");
                            return WrapTask(task, method, args, attribute, sw, options);
                        }
                    }

                    return WrapTask(task, method, args, attribute, sw, options);
                }

                // 2. 處理 ValueTask<T>
                var valueTaskResultType = GetValueTaskResultType(type);
                if (valueTaskResultType != null)
                {
                    try
                    {
                        var taskObj = type.GetMethod("AsTask")!.Invoke(result, null)!;
                        var wrappedTask = (Task)GetWrapTaskGenericMethod(valueTaskResultType)
                            .Invoke(this, new[] { taskObj, method, args, attribute, sw, options })!;
                        return Activator.CreateInstance(typeof(ValueTask<>).MakeGenericType(valueTaskResultType), wrappedTask)!;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[ErrorLogAspect] WrapValueTask failed: {ex.Message}");
                        return result;
                    }
                }

                // 3. 處理純 ValueTask
                if (result is ValueTask vTask)
                    return new ValueTask(WrapTask(vTask.AsTask(), method, args, attribute, sw, options));

                // 4. 處理 IEnumerable<Task>
                if (result is IEnumerable enumerable && !(result is string))
                {
                    var items = enumerable.Cast<object>().ToList();
                    if (items.Any(i => i is Task))
                    {
                        var wrappedList = items
                            .Select(i => i is Task t ? WrapTask(t, method, args, attribute, sw, options) : i)
                            .ToList();

                        if (type.IsArray)
                        {
                            var elementType = type.GetElementType()!;
                            var array = Array.CreateInstance(elementType, wrappedList.Count);
                            for (int i = 0; i < wrappedList.Count; i++) array.SetValue(wrappedList[i], i);
                            return array;
                        }

                        if (type.IsGenericType &&
                            (type.GetGenericTypeDefinition() == typeof(List<>) ||
                             type.GetGenericTypeDefinition().GetInterfaces().Contains(typeof(IList))))
                        {
                            try
                            {
                                var list = (IList)Activator.CreateInstance(type)!;
                                foreach (var item in wrappedList) list.Add(item);
                                return list;
                            }
                            catch { /* 退回 List<object> */ }
                        }

                        return wrappedList;
                    }
                }

                CheckPerformance(sw, options, method, args, attribute);
                return result;
            }
            catch (Exception ex)
            {
                CheckPerformance(sw, options, method, args, attribute);
                if (options.EnableErrorLogging)
                    LogException(ex, method, args, attribute, options);
                throw;
            }
        }

        // -------------------------------------------------------------------------
        // 非同步包裝方法
        // -------------------------------------------------------------------------

        /// <summary>
        /// 包裝純 <see cref="Task"/>（無回傳值），在 finally 計時、catch 記錄例外。
        /// </summary>
        private async Task WrapTask(
            Task task, MethodBase method, object[] args,
            ErrorLogAttribute attr, Stopwatch? sw, LogAOPOptions options)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (options.EnableErrorLogging)
                    LogException(ex, method, args, attr, options);
                throw;
            }
            finally
            {
                CheckPerformance(sw, options, method, args, attr);
            }
        }

        /// <summary>
        /// 包裝 <see cref="Task{T}"/>，透過 Reflection 呼叫以保持泛型回傳型別一致。
        /// </summary>
        private async Task<T> WrapTaskGeneric<T>(
            Task<T> task, MethodBase method, object[] args,
            ErrorLogAttribute attr, Stopwatch? sw, LogAOPOptions options)
        {
            try
            {
                return await task.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (options.EnableErrorLogging)
                    LogException(ex, method, args, attr, options);
                throw;
            }
            finally
            {
                CheckPerformance(sw, options, method, args, attr);
            }
        }

        // -------------------------------------------------------------------------
        // 效能計時
        // -------------------------------------------------------------------------

        /// <summary>
        /// 停止計時器並判斷是否需要發出效能警告。
        /// Issue #3：加入 <c>sw.IsRunning</c> 判斷，防止 Stopwatch 被重複停止導致耗時數值不準確。
        /// </summary>
        private void CheckPerformance(
            Stopwatch? sw, LogAOPOptions options,
            MethodBase method, object[] args, ErrorLogAttribute attr)
        {
            // Issue #3：IsRunning guard，確保只停一次
            if (sw == null || !sw.IsRunning) return;

            sw.Stop();
            if (sw.ElapsedMilliseconds > options.SlowExecutionThresholdMs)
                LogPerformanceWarning(method, args, attr, sw.ElapsedMilliseconds, options);
        }

        // -------------------------------------------------------------------------
        // Issue #2：抽取共用的參數格式化方法（LogException 與 LogPerformanceWarning 共用）
        // -------------------------------------------------------------------------

        /// <summary>
        /// 將單一方法參數格式化為安全的字串，自動處理敏感屏蔽與長度截斷。
        /// </summary>
        /// <param name="paramInfo">參數的反射元資料，可能為 null。</param>
        /// <param name="val">參數的實際值。</param>
        /// <param name="options">目前生效的 LogAOP 設定。</param>
        /// <returns>格式化後的安全字串（敏感資料以 MaskText 取代）。</returns>
        private string FormatParameterValue(
            ParameterInfo? paramInfo, object? val, LogAOPOptions options)
        {
            var name = paramInfo?.Name ?? string.Empty;

            // Issue #2：效能 Log 也套用相同的敏感屏蔽邏輯
            var isSensitive = paramInfo?.GetCustomAttribute<SensitiveDataAttribute>() != null;
            if (!isSensitive && options.EnableAutoMasking)
                isSensitive = options.SensitiveKeys
                    .Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);

            if (isSensitive) return options.MaskText;

            var valueStr = val?.ToString() ?? "null";
            return valueStr.Length > options.ParameterMaxLength
                ? valueStr.Substring(0, options.ParameterMaxLength) + "...(truncated)"
                : valueStr;
        }

        /// <summary>
        /// 將方法的所有參數格式化為鍵值字典（已套用敏感屏蔽）。
        /// </summary>
        private Dictionary<string, string> BuildParameterDict(
            MethodBase method, object[] args, LogAOPOptions options)
        {
            var dict = new Dictionary<string, string>();
            if (args == null || args.Length == 0) return dict;

            var methodParams = method.GetParameters();
            for (int i = 0; i < args.Length; i++)
            {
                var paramInfo = methodParams.Length > i ? methodParams[i] : null;
                var name = paramInfo?.Name ?? $"arg{i}";
                dict[name] = FormatParameterValue(paramInfo, args[i], options);
            }
            return dict;
        }

        // -------------------------------------------------------------------------
        // 例外記錄
        // -------------------------------------------------------------------------

        /// <summary>
        /// 記錄例外至 ILogger 與獨立檔案，並驅動所有已設定的 <see cref="ILogAOPSink"/>。
        /// Issue #5：在 Log 內容中加入 CorrelationId。
        /// Issue #9：使用結構化 Log 參數，與 Seq/Application Insights 整合。
        /// </summary>
        private void LogException(
            Exception ex, MethodBase method, object[] args,
            ErrorLogAttribute attr, LogAOPOptions options)
        {
            // Issue #5：取得 CorrelationId（自訂 → Activity.TraceId → 隨機短碼）
            var correlationId = options.CorrelationIdFactory?.Invoke()
                ?? System.Diagnostics.Activity.Current?.TraceId.ToString()
                ?? Guid.NewGuid().ToString("N").Substring(0, 8);

            var logger = LogAOPConfig.GetLogger(
                attr.CategoryName ?? method.DeclaringType?.FullName ?? "ErrorLogAspect");

            var location = $"{method.DeclaringType?.FullName}.{method.Name}";
            var errorCategory = GetErrorCategory(ex);
            var paramDict = BuildParameterDict(method, args, options);

            // 組裝人類可讀的 Log 內容
            var sbParams = new System.Text.StringBuilder();
            if (paramDict.Count > 0)
                foreach (var kv in paramDict)
                    sbParams.AppendLine($"  - {kv.Key}: {kv.Value}");
            else
                sbParams.Append("  (None)");

            var logBuilder = new System.Text.StringBuilder();
            logBuilder.AppendLine();
            logBuilder.AppendLine("================================================================================");
            logBuilder.AppendLine($"[觸發時間] {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
            logBuilder.AppendLine($"[追蹤 ID]  {correlationId}");   // Issue #5
            logBuilder.AppendLine($"[錯誤位置] {location}");
            logBuilder.AppendLine($"[錯誤分類] {errorCategory}");
            logBuilder.AppendLine($"[錯誤類型] {ex.GetType().FullName}");
            logBuilder.AppendLine("[傳入參數]");
            logBuilder.Append(sbParams);
            if (!sbParams.ToString().EndsWith(Environment.NewLine)) logBuilder.AppendLine();
            logBuilder.AppendLine("[錯誤訊息]");
            logBuilder.AppendLine(GetFullExceptionMessage(ex));
            logBuilder.AppendLine("[詳細堆疊]");
            logBuilder.AppendLine(ex.StackTrace);
            logBuilder.AppendLine("================================================================================");

            var finalLog = logBuilder.ToString();

            // Issue #9：結構化 Log（可被 Seq/Application Insights 索引欄位）
            logger.Log(
                attr.LogLevel, ex,
                "[LogAOP] {MethodName} 發生 {ExceptionType} | 追蹤ID: {CorrelationId} | 分類: {ErrorCategory}",
                location, ex.GetType().Name, correlationId, errorCategory);

            // 人類可讀的詳細 Log 保留給檔案
            if (options.EnableFileLogging && !string.IsNullOrEmpty(options.LogFilePath))
                InternalFileLogger.WriteLog(options.LogFilePath!, finalLog);

            // Issue #7：驅動所有自訂 Sink
            if (options.Sinks != null && options.Sinks.Count > 0)
            {
                var context = new LogAOPContext
                {
                    MethodFullName = location,
                    CorrelationId = correlationId,
                    Exception = ex,
                    ElapsedMs = 0,
                    Parameters = paramDict,
                    Timestamp = DateTime.Now,
                    ErrorCategory = errorCategory
                };
                foreach (var sink in options.Sinks)
                {
                    try { sink.OnException(context); }
                    catch (Exception sinkEx)
                    {
                        Debug.WriteLine($"[ErrorLogAspect] Sink.OnException 失敗: {sinkEx.Message}");
                    }
                }
            }
        }

        // -------------------------------------------------------------------------
        // 效能警告記錄
        // -------------------------------------------------------------------------

        /// <summary>
        /// 記錄效能過慢警告至 ILogger 與 Sink。
        /// Issue #2：改用共用的 <see cref="FormatParameterValue"/> 方法，補齊敏感屏蔽。
        /// </summary>
        private void LogPerformanceWarning(
            MethodBase method, object[] args,
            ErrorLogAttribute attr, long elapsedMs, LogAOPOptions options)
        {
            // Issue #5：效能 Log 也附帶 CorrelationId
            var correlationId = options.CorrelationIdFactory?.Invoke()
                ?? System.Diagnostics.Activity.Current?.TraceId.ToString()
                ?? Guid.NewGuid().ToString("N").Substring(0, 8);

            var logger = LogAOPConfig.GetLogger("SlowExecutionLog");
            var location = $"{method.DeclaringType?.FullName}.{method.Name}";
            var paramDict = BuildParameterDict(method, args, options);

            var logBuilder = new System.Text.StringBuilder();
            logBuilder.AppendLine();
            logBuilder.AppendLine("================================================================================");
            logBuilder.AppendLine($"[效能過慢警告] {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
            logBuilder.AppendLine($"[追蹤 ID]    {correlationId}");  // Issue #5
            logBuilder.AppendLine($"[執行位置]   {location}");
            logBuilder.AppendLine($"[耗時]       {elapsedMs} ms");

            if (attr.LogParameters && paramDict.Count > 0)
            {
                logBuilder.AppendLine("[傳入參數]");
                foreach (var kv in paramDict)
                    logBuilder.AppendLine($"  - {kv.Key}: {kv.Value}");  // Issue #2：已套用屏蔽
            }
            logBuilder.AppendLine("================================================================================");

            var finalLog = logBuilder.ToString();

            // Issue #9：結構化 Log
            logger.LogWarning(
                "[LogAOP-Perf] {MethodName} 執行 {ElapsedMs}ms 超過門檻 | 追蹤ID: {CorrelationId}",
                location, elapsedMs, correlationId);

            if (options.EnableFileLogging && !string.IsNullOrEmpty(options.LogFilePath))
                InternalFileLogger.WriteLog(options.LogFilePath!, finalLog);

            // Issue #7：驅動 Sink
            if (options.Sinks != null && options.Sinks.Count > 0)
            {
                var context = new LogAOPContext
                {
                    MethodFullName = location,
                    CorrelationId = correlationId,
                    ElapsedMs = elapsedMs,
                    Parameters = paramDict,
                    Timestamp = DateTime.Now
                };
                foreach (var sink in options.Sinks)
                {
                    try { sink.OnSlowExecution(context); }
                    catch (Exception sinkEx)
                    {
                        Debug.WriteLine($"[ErrorLogAspect] Sink.OnSlowExecution 失敗: {sinkEx.Message}");
                    }
                }
            }
        }

        // -------------------------------------------------------------------------
        // 輔助方法
        // -------------------------------------------------------------------------

        /// <summary>向上遍歷繼承鏈，找出 Task&lt;T&gt; 的泛型結果型別。</summary>
        private Type? GetTaskResultType(Type type)
        {
            var current = type;
            while (current != null && current != typeof(object))
            {
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Task<>))
                    return current.GetGenericArguments()[0];
                current = current.BaseType;
            }
            return null;
        }

        /// <summary>判斷型別是否為 ValueTask&lt;T&gt; 並回傳其泛型結果型別。</summary>
        private Type? GetValueTaskResultType(Type type)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueTask<>))
                return type.GetGenericArguments()[0];
            return null;
        }

        /// <summary>
        /// 根據例外型別回傳繁體中文分類說明，協助快速判斷錯誤根因。
        /// </summary>
        /// <param name="ex">發生的例外。</param>
        /// <returns>繁體中文錯誤分類字串。</returns>
        private string GetErrorCategory(Exception ex) => ex switch
        {
            NullReferenceException =>
                "空值引用錯誤 (Null Reference) - 程式試圖存取不存在的物件。",
            ArgumentException or InvalidCastException =>
                "參數或型別錯誤 (Type/Argument Error) - 傳入資料格式不符或轉型失敗。",
            TimeoutException =>
                "連線逾時 (Timeout) - 執行時間過長或資料庫連線超時。",
            System.Data.Common.DbException =>
                "資料庫錯誤 (SQL/Database Error) - 指令執行失敗或資料庫異常。",
            UnauthorizedAccessException =>
                "權限不足 (Access Denied) - 程式無權存取特定檔案或資源。",
            NotImplementedException =>
                "功能尚未實作 (Not Implemented) - 調用了尚未開發完成的接口。",
            OperationCanceledException =>
                "操作已取消 (Cancelled) - 請求被 CancellationToken 中斷。",
            _ => "系統未預期例外 (Unexpected Exception) - 請查看詳細堆疊資訊。"
        };

        /// <summary>
        /// 展開完整的例外訊息，包含所有層級的 InnerException。
        /// </summary>
        /// <param name="ex">起始例外。</param>
        /// <returns>多行縮排格式的例外訊息字串。</returns>
        private string GetFullExceptionMessage(Exception ex)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"  {ex.Message}");
            var inner = ex.InnerException;
            int level = 1;
            while (inner != null)
            {
                string indent = new string(' ', level * 2);
                sb.AppendLine($"{indent}└─ [內部原因 {level}] {inner.Message}");
                inner = inner.InnerException;
                level++;
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// 決定此方法是否應被攔截，依序套用黑名單 → 白名單 → Attribute 強制規則。
        /// </summary>
        /// <param name="method">目標方法。</param>
        /// <param name="options">目前設定。</param>
        /// <param name="hasAttribute">目標方法是否帶有 <see cref="ErrorLogAttribute"/>。</param>
        /// <returns>應攔截則 true，否則 false。</returns>
        private bool ShallIntercept(MethodBase method, LogAOPOptions options, bool hasAttribute)
        {
            // [ErrorLog] Attribute 強制攔截，不受命名空間規則限制
            if (hasAttribute) return true;

            var ns = method.DeclaringType?.Namespace;
            if (string.IsNullOrEmpty(ns)) return false;

            // 黑名單優先
            if (options.ExcludeNamespaces?.Any(x =>
                    ns!.StartsWith(x, StringComparison.OrdinalIgnoreCase)) == true)
                return false;

            // 白名單次之
            if (options.IncludeNamespaces?.Count > 0)
                return options.IncludeNamespaces.Any(x =>
                    ns!.StartsWith(x, StringComparison.OrdinalIgnoreCase));

            return false;
        }
    }
}
