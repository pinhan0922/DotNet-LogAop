using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LogAOP.Core.Extensions
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// 註冊 LogAOP 核心功能並綁定 ILoggerFactory
        /// </summary>
        public static IServiceCollection AddErrorLogAOP(this IServiceCollection services, Action<LogAOPOptions>? configure = null)
        {
            if (configure != null)
            {
                var options = new LogAOPOptions();
                configure(options);
                LogAOPConfig.Options = options;
                
                // 註冊至 IOptionsMonitor 體系
                services.Configure(configure);
            }

            // 在建構 ServiceProvider 後初始化全域 Logger
            var serviceProvider = services.BuildServiceProvider();
            LogAOPConfig.ServiceProvider = serviceProvider;

            var loggerFactory = serviceProvider.GetService<ILoggerFactory>();
            
            if (loggerFactory != null)
            {
                LogAOPConfig.LoggerFactory = loggerFactory;
            }

            return services;
        }
    }
}
