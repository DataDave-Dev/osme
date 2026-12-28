// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Runtime.Versioning;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Options;

namespace Osme.Host;

/// <summary>
/// Lets the server tell Windows it is there before getting ready. Windows waits thirty seconds for
/// a service and then gives it up; .NET tells it at the very end, and before that OSME may have a
/// whole database to bring up to date (change 0-5-1, decision 19).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PromptServiceLifetime(
    IHostEnvironment environment, IHostApplicationLifetime application, ILoggerFactory loggers,
    IOptions<HostOptions> host, IOptions<WindowsServiceLifetimeOptions> service)
    : WindowsServiceLifetime(environment, application, loggers, host, service), IHostLifetime
{
    private Task? _told;

    /// <summary>The first call tells Windows; the one .NET makes later finds it done.</summary>
    Task IHostLifetime.WaitForStartAsync(CancellationToken cancellationToken) => _told ??= WaitForStartAsync(cancellationToken);
}
