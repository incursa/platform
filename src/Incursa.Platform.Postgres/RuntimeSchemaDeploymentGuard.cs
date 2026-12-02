// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0.

using Microsoft.Extensions.Hosting;

namespace Incursa.Platform;

internal static class RuntimeSchemaDeploymentGuard
{
    public static void EnsureAllowed(string? environmentName)
    {
        if (!StringComparer.OrdinalIgnoreCase.Equals(environmentName, Environments.Development))
        {
            throw new InvalidOperationException(
                "Runtime schema deployment is forbidden outside Development. Use the dedicated migration CLI and migration identity.");
        }
    }
}
