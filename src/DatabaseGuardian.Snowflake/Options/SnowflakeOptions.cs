namespace DatabaseGuardian.Snowflake.Options;

public sealed record SnowflakeOptions
{
    public required string ConnectionString { get; set; }

    public int BatchSize { get; set; } = 50;
}
