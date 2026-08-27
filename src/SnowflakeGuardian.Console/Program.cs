using Serilog;
using Serilog.Events;
using SnowflakeGuardian.Console;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .WriteTo.Console(outputTemplate: "{Timestamp:HH:mm:ss} [{Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
    .Enrich.FromLogContext()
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
    Log.Information("SnowflakeGuardian shutting down");
    await Log.CloseAndFlushAsync();
}

