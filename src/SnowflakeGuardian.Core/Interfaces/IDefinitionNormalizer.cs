using SnowflakeGuardian.Core.Enums;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IDefinitionNormalizer
{
    string Normalize(DatabaseObjectType type, string definition);
}
