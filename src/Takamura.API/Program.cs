using Scalar.AspNetCore;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddInfrastructure(builder.Configuration)
    .AddUsers()
    .AddProblemDetails()
    .AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.MapOpenApi();
app.MapScalarApiReference();
app.MapHealthChecks("/health");

app.Run();
