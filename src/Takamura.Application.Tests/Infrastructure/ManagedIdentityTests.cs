using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.BillImages;

namespace Takamura.Application.Tests.Infrastructure;

// DEC-026 and DEC-027: in Azure the API signs in as itself, so no password or key is stored. Only Azure can issue that sign-in,
// so these check what can be wrong before it: the address is accepted, and SqlClient knows how to ask.
public sealed class ManagedIdentityTests
{
    [Fact]
    public void The_images_accept_the_address_of_a_storage_account_instead_of_a_connection_string()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:TakamuraImages"] = "https://takamura.blob.core.windows.net" })
            .Build();

        using var services = new ServiceCollection().AddBillImages(configuration).BuildServiceProvider();

        Assert.NotNull(services.GetRequiredService<BillImageStore>());
    }

    [Fact]
    public void The_database_can_be_opened_with_a_managed_identity() =>
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity));
}
