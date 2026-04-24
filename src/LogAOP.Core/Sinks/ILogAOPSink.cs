namespace LogAOP.Core.Sinks
{
    /// <summary>
    /// LogAOP 輸出 Sink 介面。
    /// 實作此介面並加入 <see cref="LogAOPOptions.Sinks"/> 清單，
    /// 即可將攔截事件輸出至任意目標（資料庫、Slack、Email 等）。
    /// </summary>
    /// <example>
    /// <code>
    /// // 自訂 Sink 範例
    /// public class SlackSink : ILogAOPSink
    /// {
    ///     public void OnException(LogAOPContext ctx)
    ///         => SlackClient.Send($"[錯誤] {ctx.MethodFullName}: {ctx.Exception?.Message}");
    ///
    ///     public void OnSlowExecution(LogAOPContext ctx)
    ///         => SlackClient.Send($"[慢速] {ctx.MethodFullName} 耗時 {ctx.ElapsedMs}ms");
    /// }
    ///
    /// // 在 Program.cs 中註冊
    /// builder.Services.AddErrorLogAOP(options =>
    ///     options.Sinks.Add(new SlackSink()));
    /// </code>
    /// </example>
    public interface ILogAOPSink
    {
        /// <summary>
        /// 當被攔截方法拋出例外時呼叫。
        /// </summary>
        /// <param name="context">包含例外詳情、參數與追蹤 ID 的上下文資料。</param>
        void OnException(LogAOPContext context);

        /// <summary>
        /// 當被攔截方法執行時間超過 <see cref="LogAOPOptions.SlowExecutionThresholdMs"/> 時呼叫。
        /// </summary>
        /// <param name="context">包含耗時、參數與追蹤 ID 的上下文資料。</param>
        void OnSlowExecution(LogAOPContext context);
    }
}
