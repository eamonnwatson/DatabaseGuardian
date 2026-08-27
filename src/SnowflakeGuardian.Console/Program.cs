using Serilog;
using Serilog.Events;
using SnowflakeGuardian.Console;
using SnowflakeGuardian.Console.Logging;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .WriteTo.Console(outputTemplate: "{Timestamp:HH:mm:ss} [{Level:u3}] [{ShortSourceContext}] {Message:lj}{NewLine}{Exception}")
    .Enrich.FromLogContext()
    .Enrich.With(new ShortSourceContextEnricher())
    .CreateLogger();

try
{
    await new GuardianCommand(args).Parse(args).InvokeAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Unhandled exception — application terminating");
}
finally
{
    await Log.CloseAndFlushAsync();
}

