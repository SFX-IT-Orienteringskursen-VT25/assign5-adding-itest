using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdditionApi.IntegrationTests;

// PUT /storage/{key}  (localStorage.setItem)
[Collection(ApiCollection.Name)]
public class SetItemTests
{
    private readonly AdditionApiFactory _factory;
    private readonly HttpClient _client;

    public SetItemTests(AdditionApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // each test uses its own key so tests dont depend on each other's data
    private static string NewKey() => $"key-{Guid.NewGuid():N}";

    [Fact]
    public async Task Put_NewKey_Returns204NoContent()
    {
        var response = await _client.PutAsJsonAsync($"/storage/{NewKey()}", "42");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Put_NewKey_SavesValueInDatabase()
    {
        var key = NewKey();

        await _client.PutAsJsonAsync($"/storage/{key}", "42");

        // read straight from sql server to prove the api uses the real database
        await using var connection = new SqlConnection(_factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT [Value] FROM AdditionDatabase.dbo.StorageItems WHERE [Key] = @key";
        command.Parameters.AddWithValue("@key", key);
        Assert.Equal("42", await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Put_ExistingKey_OverwritesValue()
    {
        var key = NewKey();

        await _client.PutAsJsonAsync($"/storage/{key}", "first");
        var response = await _client.PutAsJsonAsync($"/storage/{key}", "second");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("second", await _client.GetFromJsonAsync<string>($"/storage/{key}"));
    }

    [Fact]
    public async Task Put_SameRequestTwice_GivesSameResult()
    {
        var key = NewKey();

        var first = await _client.PutAsJsonAsync($"/storage/{key}", "42");
        var second = await _client.PutAsJsonAsync($"/storage/{key}", "42");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal("42", await _client.GetFromJsonAsync<string>($"/storage/{key}"));
    }

    [Fact]
    public async Task Put_DifferentKeys_DoNotAffectEachOther()
    {
        var keyA = NewKey();
        var keyB = NewKey();

        await _client.PutAsJsonAsync($"/storage/{keyA}", "a");
        await _client.PutAsJsonAsync($"/storage/{keyB}", "b");

        Assert.Equal("a", await _client.GetFromJsonAsync<string>($"/storage/{keyA}"));
        Assert.Equal("b", await _client.GetFromJsonAsync<string>($"/storage/{keyB}"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello world")]
    [InlineData("åäö ✓ 你好")]
    [InlineData("{\"looks\":\"like json\"}")]
    public async Task Put_VariousValues_AreStoredExactly(string value)
    {
        var key = NewKey();

        var response = await _client.PutAsJsonAsync($"/storage/{key}", value);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(value, await _client.GetFromJsonAsync<string>($"/storage/{key}"));
    }

    [Fact]
    public async Task Put_VeryLongValue_IsStored()
    {
        var key = NewKey();
        var value = new string('x', 100_000);

        await _client.PutAsJsonAsync($"/storage/{key}", value);

        Assert.Equal(value, await _client.GetFromJsonAsync<string>($"/storage/{key}"));
    }

    [Fact]
    public async Task Put_KeyAtMaxLength_Returns204NoContent()
    {
        var key = new string('k', Database.MaxKeyLength - 36) + Guid.NewGuid().ToString("D");

        var response = await _client.PutAsJsonAsync($"/storage/{key}", "42");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // ---- negative tests ----

    [Fact]
    public async Task Put_KeyTooLong_Returns400BadRequest()
    {
        var key = new string('k', Database.MaxKeyLength + 1);

        var response = await _client.PutAsJsonAsync($"/storage/{key}", "42");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/storage/{key}")).StatusCode);
    }

    [Theory]
    [InlineData("42")]               // a number, not a string
    [InlineData("{\"value\":\"42\"}")] // an object, not a string
    [InlineData("[\"42\"]")]          // an array, not a string
    [InlineData("\"not closed")]     // broken json
    [InlineData("null")]             // no value
    [InlineData("")]                 // empty body
    public async Task Put_BodyIsNotAJsonString_Returns400BadRequest(string body)
    {
        var key = NewKey();
        var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await _client.PutAsync($"/storage/{key}", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        // nothing should have been saved
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/storage/{key}")).StatusCode);
    }

    [Fact]
    public async Task Put_BodyIsNotJson_Returns415UnsupportedMediaType()
    {
        var content = new StringContent("42", Encoding.UTF8, "text/plain");

        var response = await _client.PutAsync($"/storage/{NewKey()}", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }
}
