using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;
using Xunit;

namespace AdditionApi.IntegrationTests;

// starts a real sql server in a docker container then starts the api in memory pointed at it
// tests create the container themselves and dotnet test is the only command needed
public class AdditionApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public string ConnectionString => _sqlContainer.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _sqlContainer.StartAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:SqlServer"] = ConnectionString,
                // the container above replaces the API's own DockerStarter
                ["StartSqlServerContainer"] = "false"
            });
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlContainer.DisposeAsync();
    }
}

// all test classes in this collection share one api and one sql server container because starting sql server takes a while
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<AdditionApiFactory>
{
    public const string Name = "Addition API";
}
