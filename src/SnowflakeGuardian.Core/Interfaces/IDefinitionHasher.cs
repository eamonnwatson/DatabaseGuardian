namespace SnowflakeGuardian.Core.Interfaces;

public interface IDefinitionHasher
{
    string ComputeHash(string normalizedDefinition);
}
