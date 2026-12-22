using Takamura.Application.Features.Users.RetrieveMe;

namespace Takamura.Application.Tests.Features.Users.RetrieveMe;

// UC-001 step 5 / UC-002: GET api/me returns the caller's own profile and its version.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveMeServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Returns_the_signed_in_users_profile()
    {
        await TestUsers.Create(sql, displayName: "Someone else");
        var id = await TestUsers.Create(sql, displayName: "Ana");
        await using var db = sql.CreateContext(TestUsers.SignedIn(id));

        var me = (await new RetrieveMeService(db, TestUsers.SignedIn(id)).Handle(CancellationToken.None)).Value;

        var stored = db.Users.Single(u => u.Id == id);
        Assert.Equal(new RetrieveMeOutput(id, stored.Email, "Ana", stored.RowVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)), me);
    }
}
