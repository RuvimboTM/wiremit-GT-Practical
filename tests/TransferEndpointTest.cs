using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Wiremit.Transfers.Api.Tests;

public class TransferEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public TransferEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PostTransfers_InvalidAmount_ReturnsBadRequest()
    {
        var payload = new
        {
            customerId = 1,
            recipientId = 1,
            amount = 5.00m
        };

        var response = await _client.PostAsJsonAsync("/transfers", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PatchCancelTransfer_PendingThenAlreadyCancelled_ReturnsOkThenConflict()
    {
        var payload = new
        {
            customerId = 1,
            recipientId = 1,
            amount = 100.00m
        };

        var createResponse = await _client.PostAsJsonAsync("/transfers", payload);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();

        var firstCancel = await _client.PatchAsync($"/transfers/{id}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, firstCancel.StatusCode);
        var cancelledBody = await firstCancel.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CANCELLED", cancelledBody.GetProperty("status").GetString());

        var secondCancel = await _client.PatchAsync($"/transfers/{id}/cancel", content: null);
        Assert.Equal(HttpStatusCode.Conflict, secondCancel.StatusCode);
    }
}