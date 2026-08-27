using Serilog.Core;
using Serilog.Events;

namespace SnowflakeGuardian.Console.Logging;

internal sealed class ShortSourceContextEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (!logEvent.Properties.TryGetValue("SourceContext", out var sourceContextValue))
            return;

        if (sourceContextValue is not ScalarValue { Value: string fullContext })
            return;

        var shortContext = GetShortContext(fullContext);
        var shortContextProperty = propertyFactory.CreateProperty("ShortSourceContext", shortContext);
        logEvent.AddPropertyIfAbsent(shortContextProperty);
    }

    private static string GetShortContext(string fullContext)
    {
        var firstDotIndex = fullContext.IndexOf('.');
        return firstDotIndex > 0 ? fullContext[(firstDotIndex + 1)..] : fullContext;
    }
}
