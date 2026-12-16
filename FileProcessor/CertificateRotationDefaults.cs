#nullable enable
using Microsoft.Extensions.Configuration;
using System.Collections.Generic;

namespace FileProcessor;

internal static class CertificateRotationDefaults
{
    internal static void EnableUnlessConfigured(ConfigurationManager configuration)
    {
        const string key = "ServiceOptions:KestrelOptions:ReloadEnabled";
        if (configuration[key] is null)
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = "true" });
        }
    }
}
