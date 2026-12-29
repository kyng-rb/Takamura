using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using Takamura.API.Common;
using Takamura.API.Features.Allocations;
using Takamura.API.Features.Balances;
using Takamura.API.Features.BillImages;
using Takamura.API.Features.Bills;
using Takamura.API.Features.Budgets;
using Takamura.API.Features.Categories;
using Takamura.API.Features.ExchangeRates;
using Takamura.API.Features.Health;
using Takamura.API.Features.History;
using Takamura.API.Features.Invitations;
using Takamura.API.Features.Members;
using Takamura.API.Features.Months;
using Takamura.API.Features.PoolEntries;
using Takamura.API.Features.ScheduledBills;
using Takamura.API.Features.SinkingFunds;
using Takamura.API.Features.Users;
using Takamura.API.Features.Users.Authenticate;
using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.BillImages;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.History;
using Takamura.Application.Features.Invitations;
using Takamura.Application.Features.Members;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.Health;
using Takamura.Application.Features.ScheduledBills;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Anywhere else is deployed: Entra's tokens only, https only, and no public description of the API.
var deployed = !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing");
var subjectClaim = AuthenticationSetup.SubjectClaim(builder.Configuration);

builder.Services
    .AddInfrastructure(builder.Configuration)
    .AddUsers()
    .AddBudgets()
    .AddCategories()
    .AddBalances()
    .AddPoolEntries()
    .AddMonths()
    .AddAllocations()
    .AddBills()
    .AddBillImages(builder.Configuration)
    .AddSinkingFunds()
    .AddInvitations()
    .AddMembers()
    .AddHistory()
    .AddExchangeRates()
    .AddScheduledBills()
    .AddHealth()
    .AddTakamuraAuthentication(builder.Configuration, deployed)
    .AddWebProtection(subjectClaim)
    .AddHostedService<StartupHealthCheck>()
    .AddHostedService<ScheduledBillsWorker>()
    .AddHostedService<BillImagesWorker>()
    .AddProblemDetails()
    .AddOpenApi()
    .ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (deployed)
{
    app.UseHttpsOnly();
    app.UseBrowserRules(builder.Configuration[AuthenticationSetup.Authority]!);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// Explicit, after the status code pages, so 401 and 403 come out as problem details (NFR-API-02).
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// The API's shape is public only where nobody else can reach it: on a developer's machine and in the tests.
if (!deployed)
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapHealthChecks("/health").AllowAnonymous();

// Every feature hangs from here: a valid token (NFR-SEC-01) and a signed-in user (UC-001) before any endpoint runs.
var api = app.MapGroup("api")
    .RequireAuthorization()
    .AddEndpointFilter(new AuthenticateUserFilter(subjectClaim))
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden);

api.MapUsers();
api.MapBudgets();
api.MapCategories();
api.MapPoolEntries();
api.MapMonths();
api.MapAllocations();
api.MapBills();
api.MapBillImages();
api.MapSinkingFunds();
api.MapInvitations();
api.MapMembers();
api.MapHistory();
api.MapExchangeRates();
api.MapScheduledBills();
api.MapHealth();
api.MapBalances();

if (deployed)
{
    app.MapWebClient();
}

app.Run();
