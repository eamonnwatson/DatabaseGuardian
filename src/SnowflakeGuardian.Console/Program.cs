using Serilog;
using SnowflakeGuardian.Console;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateBootstrapLogger();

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

