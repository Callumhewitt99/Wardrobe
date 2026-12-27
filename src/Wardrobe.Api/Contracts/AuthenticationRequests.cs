using System.ComponentModel.DataAnnotations;

namespace Wardrobe.Api.Contracts;

public sealed record LoginRequest(
    [property: Required, StringLength(128, MinimumLength = 1), DataType(DataType.Password)] string Password);

public sealed record CsrfTokenResponse(string RequestToken, string HeaderName);
