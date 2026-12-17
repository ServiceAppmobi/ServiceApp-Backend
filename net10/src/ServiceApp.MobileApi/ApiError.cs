namespace ServiceApp.MobileApi;
// Legacy error shape: HTTP 400 { "code": "<3-digit string>", "message": "..." }
// 401 Api-Key -> code 503, 401 user token -> code 501 (legacy ApiAuthorize).
public static class ApiError
{
    public static IResult Bad(string code, string message) =>
        Results.Json(new { code, message }, statusCode: 400);
    public static IResult ApiKeyUnauthorized() =>
        Results.Json(new { code = "503", message = "Invalid Api-Key." }, statusCode: 401);
    public static IResult TokenUnauthorized() =>
        Results.Json(new { code = "501", message = "Invalid or expired token." }, statusCode: 401);
    public static IResult PlainBad(string message) =>
        Results.Json(new { message }, statusCode: 400);
}
