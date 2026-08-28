using DatabaseGuardian.Core.Models;
using FluentResults;

namespace DatabaseGuardian.Core.Interfaces;

public interface IDefinitionDiffer
{
    Result<DefinitionDiff> CreateDiff(string expectedDefinition, string actualDefinition);
}
