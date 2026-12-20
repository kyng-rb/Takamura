using System.Text.Json;
using FluentResults;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Takamura.API.Common;
using Takamura.Application.Common;

namespace Takamura.API.Tests.Common;

// NFR-API-02 / DEC-010: every service result maps to one status code, and every error body is problem details.
public sealed class ResultExtensionsTests
{
    [Fact]
    public async Task Success_without_value_is_204()
    {
        var response = await Execute(Result.Ok().ToHttp());

        Assert.Equal(StatusCodes.Status204NoContent, response.Status);
    }

    [Fact]
    public async Task Success_with_value_is_200_with_the_value_as_json()
    {
        var response = await Execute(Result.Ok(new Sample("Casa")).ToHttp());

        Assert.Equal(StatusCodes.Status200OK, response.Status);
        Assert.Equal("Casa", response.Json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Plain_error_is_400_problem_details()
    {
        var response = await Execute(Result.Fail("Title is required").ToHttp());

        AssertProblem(response, StatusCodes.Status400BadRequest, "Title is required");
    }

    [Fact]
    public async Task Not_found_error_is_404()
    {
        var response = await Execute(Result.Fail(new NotFoundError("Budget does not exist")).ToHttp());

        AssertProblem(response, StatusCodes.Status404NotFound, "Budget does not exist");
    }

    [Fact]
    public async Task Forbidden_error_is_403()
    {
        var response = await Execute(Result.Fail(new ForbiddenError("Only the owner can do this")).ToHttp());

        AssertProblem(response, StatusCodes.Status403Forbidden, "Only the owner can do this");
    }

    [Fact]
    public async Task Stale_version_error_is_412()
    {
        var response = await Execute(Result.Fail(new PreconditionFailedError("Budget was changed by someone else")).ToHttp());

        AssertProblem(response, StatusCodes.Status412PreconditionFailed, "Budget was changed by someone else");
    }

    [Fact]
    public async Task Typed_error_on_a_result_with_value_keeps_its_status()
    {
        var response = await Execute(Result.Fail<Sample>(new NotFoundError("Budget does not exist")).ToHttp());

        AssertProblem(response, StatusCodes.Status404NotFound, "Budget does not exist");
    }

    [Fact]
    public async Task Several_errors_are_all_listed_and_joined_in_detail()
    {
        var response = await Execute(Result.Fail(["Title is required", "Currency is required"]).ToHttp());

        Assert.Equal(StatusCodes.Status400BadRequest, response.Status);
        Assert.Equal("Title is required. Currency is required", response.Json.GetProperty("detail").GetString());
        Assert.Equal(["Title is required", "Currency is required"], Errors(response));
    }

    private sealed record Sample(string Title);

    private sealed record Response(int Status, JsonElement Json);

    private static void AssertProblem(Response response, int status, string message)
    {
        Assert.Equal(status, response.Status);
        Assert.Equal(status, response.Json.GetProperty("status").GetInt32());
        Assert.Equal(message, response.Json.GetProperty("detail").GetString());
        Assert.Equal([message], Errors(response));
    }

    private static string[] Errors(Response response) =>
        [.. response.Json.GetProperty("errors").EnumerateArray().Select(e => e.GetString() ?? string.Empty)];

    private static async Task<Response> Execute(IResult result)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        context.Response.Body = new MemoryStream();

        await result.ExecuteAsync(context);

        context.Response.Body.Position = 0;
        var json = context.Response.Body.Length == 0
            ? default
            : (await JsonDocument.ParseAsync(context.Response.Body)).RootElement;
        return new Response(context.Response.StatusCode, json);
    }
}
