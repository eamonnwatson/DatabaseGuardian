namespace DatabaseGuardian.Core.Interfaces;

public interface IDefinitionHasher
{
    string ComputeHash(string normalizedDefinition);
}
