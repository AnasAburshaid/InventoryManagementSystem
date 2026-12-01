using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class AgentProposalContractTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task ApprovalRejectsAnUnknownCredential()
    {
        using var client = factory.CreateUserClient("test-admin", "Admin");
        var response = await client.PostAsJsonAsync(
            $"/api/warehouses/{Guid.NewGuid()}/purchase-order-proposals/{Guid.NewGuid()}/approve",
            new { token = "not-a-server-issued-proposal" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

