using DatabaseGuardian.Core.Enums;

namespace DatabaseGuardian.Core.Interfaces;

public interface IDefinitionNormalizer
{
    string Normalize(DatabaseObjectType type, string definition);
}
