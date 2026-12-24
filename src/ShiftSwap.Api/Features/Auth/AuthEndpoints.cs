using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features.Auth;

public record LoginRequest([Required, EmailAddress, MaxLength(256)] string Email, [Required, MaxLength(128)] string Password);

public static class AuthEndpoints
{
    public const string LoginRateLimit = "login";

    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/auth").WithTags("Auth").AllowAnonymous();

        group.MapPost("/login", async (LoginRequest request, SignInManager<AppUser> signIn) =>
        {
            // No account lockout: the demo logins are public, so anyone could lock everyone out.
            // The per-address rate limit slows down password guessing instead.
            var result = await signIn.PasswordSignInAsync(request.Email, request.Password, isPersistent: true, lockoutOnFailure: false);
            return result.Succeeded
                ? Results.NoContent()
                : Results.Problem(statusCode: 401, title: "Sign-in failed", detail: "Wrong email or password.");
        })
        .RequireRateLimiting(LoginRateLimit)
        .Produces(204).ProducesProblem(401).ProducesProblem(429);

        group.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).Produces(204);
    }
}
