using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Diagnostics;
using AspectInjector.Broker;
using LogAOP.Core.Attributes;
using Microsoft.Extensions.Logging;

namespace LogAOP.Core.Aspects
{
    [Aspect(Scope.Global)]
    public class ErrorLogAspect
    {
        [Advice(Kind.Around, Targets = Target.Method)]
        public object Handle(
            [Argument(Source.Target)] Func<object[], object> target,
            [Argument(Source.Arguments)] object[] args,
            [Argument(Source.Metadata)] MethodBase method,
            [Argument(Source.Triggers)] Attribute[] triggers)
        {
            var attribute = triggers.OfType<ErrorLogAttribute>().FirstOrDefault();
            var options = LogAOPConfig.Options;

            // 命名空間過濾邏輯 (全域掃描時的核心過濾)
            if (!ShallIntercept(method, options, attribute != null))
            {
                return target(args);
            }

            if (attribute == null) attribute = new ErrorLogAttribute(); // 即使沒有 Attribute (全域注入)，也要有預設屬性
            var sw = options.EnablePerformanceLogging ? System.Diagnostics.Stopwatch.StartNew() : null;

            try
            {
                var result = target(args);

                if (result == null)
                {
                    CheckPerformance(sw, options, method, args, attribute);
                    return null!;
                }

                var type = result.GetType();

                // 1. 處理 Task 或 Task<T> (包含繼承自 Task<T> 的類型如 AsyncStateMachineBox)
                if (result is Task task)
                {
                    var resultType = GetTaskResultType(type);

                    // 如果從運行時類型找不到，則嘗試從方法返回類型找 (處理某些 AOP 可能掩蓋真實類型的情況)
                    if (resultType == null && method is MethodInfo methodInfo)
                    {
                        resultType = GetTaskResultType(methodInfo.ReturnType);
                    }

                    if (resultType != null)
                    {
                        try
                        {
                            var invokeResult = GetType()
                                .GetMethod(nameof(WrapTaskGeneric), BindingFlags.NonPublic | BindingFlags.Instance)
                                !.MakeGenericMethod(resultType)
                                .Invoke(this, new object?[] { task, method, args, attribute, sw, options });
                            return invokeResult!;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[ErrorLogAspect] Failed to wrap generic task: {ex.Message}");
                            return WrapTask(task, method, args, attribute, sw, options);
                        }
                    }

                    return WrapTask(task, method, args, attribute, sw, options);
                }

                // 2. 處理 ValueTask<T> 或 ValueTask
                var valueTaskResultType = GetValueTaskResultType(type);
                if (valueTaskResultType != null)
                {
                    try
                    {
                        // 透過 AsTask() 轉為 Task<T> 處理，再轉回 ValueTask<T>
                        var taskObj = type.GetMethod("AsTask")!.Invoke(result, null)!;

                        var wrappedTask = (Task)GetType()
                            .GetMethod(nameof(WrapTaskGeneric), BindingFlags.NonPublic | BindingFlags.Instance)
                            !.MakeGenericMethod(valueTaskResultType)
                            .Invoke(this, new[] { taskObj, method, args, attribute, sw, options })!;

                        var valueTaskType = typeof(ValueTask<>).MakeGenericType(valueTaskResultType);
                        return Activator.CreateInstance(valueTaskType, wrappedTask)!;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[ErrorLogAspect] Failed to wrap generic ValueTask: {ex.Message}");
                        return result;
                    }
                }

                if (result is ValueTask vTask)
                {
                    return new ValueTask(WrapTask(vTask.AsTask(), method, args, attribute, sw, options));
                }

                // 3. 處理 List<Task> 或 IEnumerable<Task>
                if (result is System.Collections.IEnumerable enumerable && !(result is string))
                {
                    var items = enumerable.Cast<object>().ToList();
                    if (items.Any(i => i is Task))
                    {
                        var wrappedList = items.Select(i => i is Task t ? WrapTask(t, method, args, attribute, sw, options) : i).ToList();
                        
                        // 嘗試維持原本的集合類型 (例如 List<Task> 或 Task[])
                        if (type.IsArray)
                        {
                            var elementType = type.GetElementType()!;
                            var array = Array.CreateInstance(elementType, wrappedList.Count);
                            for (int i = 0; i < wrappedList.Count; i++) array.SetValue(wrappedList[i], i);
                            return array;
                        }

                        if (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(List<>) || type.GetGenericTypeDefinition().GetInterfaces().Contains(typeof(IList))))
                        {
                            try
                            {
                                var list = (IList)Activator.CreateInstance(type)!;
                                foreach (var item in wrappedList) list.Add(item);
                                return list;
                            }
                            catch
                            {
                                // 忽略建立失敗，退回到回傳 List<object>
                            }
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
                {
                    LogException(ex, method, args, attribute, options);
                }
                throw;
            }
        }

        private Type? GetTaskResultType(Type type)
        {
            var current = type;
            while (current != null && current != typeof(object))
            {
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Task<>))
                {
                    return current.GetGenericArguments()[0];
                }
                current = current.BaseType;
            }
            return null;
        }

        private Type? GetValueTaskResultType(Type type)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueTask<>))
            {
                return type.GetGenericArguments()[0];
            }
            return null;
        }

        private async Task WrapTask(Task task, MethodBase method, object[] args, ErrorLogAttribute attr, System.Diagnostics.Stopwatch? sw, LogAOPOptions options)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (options.EnableErrorLogging)
                {
                    LogException(ex, method, args, attr, options);
                }
                throw;
            }
            finally
            {
                CheckPerformance(sw, options, method, args, attr);
            }
        }

        // 針對 Task<T> 的處理 (透過 Reflection 呼叫以保持回傳型別一致)
        private async Task<T> WrapTaskGeneric<T>(Task<T> task, MethodBase method, object[] args, ErrorLogAttribute attr, System.Diagnostics.Stopwatch? sw, LogAOPOptions options)
        {
            try
            {
                return await task.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (options.EnableErrorLogging)
                {
                    LogException(ex, method, args, attr, options);
                }
                throw;
            }
            finally
            {
                CheckPerformance(sw, options, method, args, attr);
            }
        }

        private void CheckPerformance(System.Diagnostics.Stopwatch? sw, LogAOPOptions options, MethodBase method, object[] args, ErrorLogAttribute attr)
        {
            if (sw == null) return;

            sw.Stop();
            if (sw.ElapsedMilliseconds > options.SlowExecutionThresholdMs)
            {
                LogPerformanceWarning(method, args, attr, sw.ElapsedMilliseconds, options);
            }
        }

        private void LogException(Exception ex, MethodBase method, object[] args, ErrorLogAttribute attr, LogAOPOptions options)
        {
            var logger = LogAOPConfig.GetLogger(attr.CategoryName ?? method.DeclaringType?.FullName ?? "ErrorLogAspect");
            
            var methodName = $"{method.DeclaringType?.Name}.{method.Name}";
            
            // 建立標準化參數清單
            var sbParams = new System.Text.StringBuilder();
            if (attr.LogParameters && args != null && args.Length > 0)
            {
                var methodParams = method.GetParameters();
                for (int i = 0; i < args.Length; i++)
                {
                    var paramInfo = methodParams.Length > i ? methodParams[i] : null;
                    var name = paramInfo?.Name ?? $"arg{i}";
                    var val = args[i];

                    var isSensitive = paramInfo?.GetCustomAttribute<SensitiveDataAttribute>() != null;
                    if (!isSensitive && options.EnableAutoMasking)
                    {
                        isSensitive = options.SensitiveKeys.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
                    }

                    string valueStr = isSensitive ? options.MaskText : (val?.ToString() ?? "null");
                    if (!isSensitive && valueStr.Length > options.ParameterMaxLength)
                    {
                        valueStr = valueStr.Substring(0, options.ParameterMaxLength) + "...(truncated)";
                    }

                    sbParams.AppendLine($"  - {name}: {valueStr}");
                }
            }
            else
            {
                sbParams.Append("  (None)");
            }

            // 分類與解釋錯誤
            string errorCategory = GetErrorCategory(ex);
            string location = $"{method.DeclaringType?.FullName}.{method.Name}";

            // 組裝標準化 Log 內容
            var logBuilder = new System.Text.StringBuilder();
            logBuilder.AppendLine();
            logBuilder.AppendLine("================================================================================");
            logBuilder.AppendLine($"[觸發時間] {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
            logBuilder.AppendLine($"[錯誤位置] {location}");
            logBuilder.AppendLine($"[錯誤分類] {errorCategory}");
            logBuilder.AppendLine($"[錯誤類型] {ex.GetType().FullName}");
            logBuilder.AppendLine("[傳入參數]");
            logBuilder.Append(sbParams.ToString());
            if (!sbParams.ToString().EndsWith(Environment.NewLine)) logBuilder.AppendLine();
            logBuilder.AppendLine($"[錯誤訊息]");
            logBuilder.AppendLine(GetFullExceptionMessage(ex));
            logBuilder.AppendLine("[詳細堆疊]");
            logBuilder.AppendLine(ex.StackTrace);
            logBuilder.AppendLine("================================================================================");

            var finalLogRecord = logBuilder.ToString();

            // 1. 輸出至 ILogger (結構化 Log)
            logger.Log(attr.LogLevel, ex, finalLogRecord);

            // 2. 獨立檔案紀錄
            if (options.EnableFileLogging && !string.IsNullOrEmpty(options.LogFilePath))
            {
                InternalFileLogger.WriteLog(options.LogFilePath!, finalLogRecord);
            }
        }

        private string GetErrorCategory(Exception ex)
        {
            return ex switch
            {
                NullReferenceException => "空值引用錯誤 (Null Reference) - 程式試圖存取不存在的物件。",
                ArgumentException or InvalidCastException => "參數或型別錯誤 (Type/Argument Error) - 傳入資料格式不符或轉型失敗。",
                TimeoutException => "連線逾時 (Timeout) - 執行時間過長或資料庫連線超時。",
                System.Data.Common.DbException => "資料庫錯誤 (SQL/Database Error) - 指令執行失敗或資料庫異常。",
                UnauthorizedAccessException => "權限不足 (Access Denied) - 程式無權存取特定檔案或資源。",
                NotImplementedException => "功能尚未實作 (Not Implemented) - 調用了尚未開發完成的接口。",
                _ => "系統未預期例外 (Unexpected Exception) - 請查看詳細堆疊資訊。"
            };
        }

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

        private void LogPerformanceWarning(MethodBase method, object[] args, ErrorLogAttribute attr, long elapsedMs, LogAOPOptions options)
        {
            var logger = LogAOPConfig.GetLogger("SlowExecutionLog");
            var location = $"{method.DeclaringType?.FullName}.{method.Name}";
            
            var logBuilder = new System.Text.StringBuilder();
            logBuilder.AppendLine();
            logBuilder.AppendLine("================================================================================");
            logBuilder.AppendLine($"[效能過慢警告] {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
            logBuilder.AppendLine($"[執行位置] {location}");
            logBuilder.AppendLine($"[耗時] {elapsedMs} ms");
            if (attr.LogParameters && args != null && args.Length > 0)
            {
                logBuilder.AppendLine("[傳入參數]");
                var methodParams = method.GetParameters();
                for (int i = 0; i < args.Length; i++)
                {
                    var paramInfo = methodParams.Length > i ? methodParams[i] : null;
                    var name = paramInfo?.Name ?? $"arg{i}";
                    var val = args[i];

                    string valueStr = val?.ToString() ?? "null";
                    if (valueStr.Length > options.ParameterMaxLength)
                    {
                        valueStr = valueStr.Substring(0, options.ParameterMaxLength) + "...(truncated)";
                    }
                    logBuilder.AppendLine($"  - {name}: {valueStr}");
                }
            }
            logBuilder.AppendLine("================================================================================");

            var finalLogRecord = logBuilder.ToString();
            logger.LogWarning(finalLogRecord);

            if (options.EnableFileLogging && !string.IsNullOrEmpty(options.LogFilePath))
            {
                InternalFileLogger.WriteLog(options.LogFilePath!, finalLogRecord);
            }
        }

        private bool ShallIntercept(MethodBase method, LogAOPOptions options, bool hasAttribute)
        {
            // 如果方法本身帶有 [ErrorLog] Attribute，則強制攔截，不論命名空間
            if (hasAttribute) return true;

            var ns = method.DeclaringType?.Namespace;
            if (string.IsNullOrEmpty(ns)) return false;

            // 1. 優先處理排除名單
            if (options.ExcludeNamespaces != null && options.ExcludeNamespaces.Any(x => ns!.StartsWith(x, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            // 2. 處理包含名單
            if (options.IncludeNamespaces != null && options.IncludeNamespaces.Count > 0)
            {
                return options.IncludeNamespaces.Any(x => ns!.StartsWith(x, StringComparison.OrdinalIgnoreCase));
            }

            // 3. 如果沒有包含名單卻啟動了全域攔截 (透過 assembly)，預設不攔截以策安全
            return false;
        }
    }
}
