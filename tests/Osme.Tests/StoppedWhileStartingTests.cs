// SPDX-License-Identifier: LGPL-3.0-or-later
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Osme.Core.Access;

namespace Osme.Tests;

/// <summary>
/// A server that is told to stop while it gets ready. For Windows, one that ends without saying it
/// stopped has fallen, and it is started again (change 0-5-1, decision 19).
/// </summary>
public class StoppedWhileStartingTests
{
    [Fact]
    public async Task Told_to_stop_while_it_gets_ready_it_says_it_stopped_and_ends_well()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var server = new OsmeApp(database.ConnectionString, Repo.Packages);
        IHostApplicationLifetime? life = null;
        await using var stopped = server.WithWebHostBuilder(host => host.ConfigureServices(services =>
            // The account of the system is made in the middle of getting ready.
            services.AddSingleton<SystemPasswordIssued>(provider => _ =>
            {
                life = provider.GetRequiredService<IHostApplicationLifetime>();
                life.StopApplication();
            })));

        var failure = Record.Exception(() => stopped.Services);

        Assert.Null(failure);
        Assert.True(life!.ApplicationStopped.IsCancellationRequested);
    }
}
