using DatabaseGuardian.Core.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace DatabaseGuardian.Core.Comparison;

internal sealed class Sha256DefinitionHasher : IDefinitionHasher
{
    public string ComputeHash(string normalizedDefinition)
    {
        ArgumentNullException.ThrowIfNull(normalizedDefinition);

        var bytes = Encoding.UTF8.GetBytes(normalizedDefinition);
        var hashBytes = SHA256.HashData(bytes);

        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
