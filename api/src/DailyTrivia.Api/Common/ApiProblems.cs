using Microsoft.AspNetCore.Http.HttpResults;

namespace DailyTrivia.Api.Common;

/// <summary>Problem responses with a stable machine-readable <c>code</c> the admin app can switch on.</summary>
public static class ApiProblems
{
    public static ProblemHttpResult Create(int statusCode, string code, string title) =>
        TypedResults.Problem(
            title: title,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
