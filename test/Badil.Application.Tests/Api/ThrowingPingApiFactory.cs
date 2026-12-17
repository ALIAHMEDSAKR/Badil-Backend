using Badil.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestPlatform.TestHost;

namespace Badil.Application.Tests.Api;

internal sealed class ThrowingPingApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<global::IPingService>();
            services.AddScoped<global::IPingService, ThrowingPingService>();
        });
    }

    private sealed class ThrowingPingService : global::IPingService
    {
        public ThrowingPingService()
        {
        }

        public Pong GetPong()
        {
            throw new InvalidOperationException(
                "Sensitive internal test exception detail.");
        }
    }
}
