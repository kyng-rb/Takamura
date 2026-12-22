using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using Takamura.API.Common;
using Takamura.API.Features.Budgets;
using Takamura.API.Features.Users;
using Takamura.API.Features.Users.Authenticate;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddInfrastructure(builder.Configuration)
    .AddUsers()
    .AddBudgets()
    .AddTakamuraAuthentication()
    .AddProblemDetails()
    .AddOpenApi()
    .ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// After the status code pages, so 401 and 403 come out as problem details (NFR-API-02). It authenticates the bearer token itself.
app.UseAuthorization();

if (!app.Environment.IsProduction())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapHealthChecks("/health").AllowAnonymous();

// Every feature hangs from here: a valid token (NFR-SEC-01) and a signed-in user (UC-001) before any endpoint runs.
var api = app.MapGroup("api")
    .RequireAuthorization()
    .AddEndpointFilter(new AuthenticateUserFilter(builder.Configuration["Auth:SubjectClaim"] ?? "oid"))
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden);

api.MapUsers();
api.MapBudgets();

app.Run();
