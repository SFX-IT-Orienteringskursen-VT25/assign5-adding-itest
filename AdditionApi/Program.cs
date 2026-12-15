using AdditionApi;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton<IDatabase, Database>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// start the MS SQL container in Docker and make sure the database and table exist
// reminder: the integration tests start their own container)
var connectionString = app.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("Connection string 'SqlServer' is missing from configuration.");
if (app.Configuration.GetValue("StartSqlServerContainer", true))
{
    await DockerStarter.StartDockerContainerAsync(connectionString);
}
app.Services.GetRequiredService<IDatabase>().Setup();

// localStorage.setItem(key, value)
// PUT: the client chooses the key, repeating the call gives the same result
// 204 No Content: success, nothing useful to send back
// 400 Bad Request: the key is longer than the database column allows
app.MapPut("/storage/{key}", (string key, [FromBody] string value, IDatabase database) =>
{
    if (key.Length > Database.MaxKeyLength)
    {
        return Results.BadRequest($"The key can be at most {Database.MaxKeyLength} characters long.");
    }

    database.SetItem(key, value);
    return Results.NoContent();
});

// localStorage.getItem(key)
// GET: read only and safe
// 200 OK + the value if it exists, 404 Not Found if not (getItem returns null)
app.MapGet("/storage/{key}", (string key, IDatabase database) =>
{
    var value = database.GetItem(key);
    return value is null ? Results.NotFound() : Results.Ok(value);
});

app.Run();

// letting the integration tests start the api with WebApplicationFactory<Program>
public partial class Program { }
