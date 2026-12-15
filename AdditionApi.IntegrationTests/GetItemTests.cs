using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace AdditionApi.IntegrationTests;

// GET /storage/{key}  (localStorage.getItem)
[Collection(ApiCollection.Name)]
public class GetItemTests(AdditionApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewKey() => $"key-{Guid.NewGuid():N}";

    [Fact]
    public async Task Get_ExistingKey_Returns200WithValue()
    {
        var key = NewKey();
        await _client.PutAsJsonAsync($"/storage/{key}", "42");

        var response = await _client.GetAsync($"/storage/{key}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("42", await response.Content.ReadFromJsonAsync<string>());
    }

    [Fact]
    public async Task Get_KeyWithSpaces_Returns200WithValue()
    {
        var key = $"my key {Guid.NewGuid():N}";
        await _client.PutAsJsonAsync($"/storage/{Uri.EscapeDataString(key)}", "42");

        var response = await _client.GetAsync($"/storage/{Uri.EscapeDataString(key)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("42", await response.Content.ReadFromJsonAsync<string>());
    }

    // negative tests

    [Fact]
    public async Task Get_MissingKey_Returns404NotFound()
    {
        var response = await _client.GetAsync($"/storage/{NewKey()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_SimilarKey_DoesNotReturnOtherKeysValue()
    {
        
        var key = NewKey();
        await _client.PutAsJsonAsync($"/storage/{key}", "42");

        var response = await _client.GetAsync($"/storage/{key}x");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutKey_Returns404NotFound()
    {
        var response = await _client.GetAsync("/storage");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_IsNotSupported_Returns405MethodNotAllowed()
    {
        var response = await _client.DeleteAsync($"/storage/{NewKey()}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }
}
