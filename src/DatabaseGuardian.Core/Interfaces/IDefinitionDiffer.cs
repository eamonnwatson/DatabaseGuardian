namespace DatabaseGuardian.Core.Interfaces;

public interface IDefinitionDiffer
{
    string CreateDiff(string expectedDefinition, string actualDefinition);
}
