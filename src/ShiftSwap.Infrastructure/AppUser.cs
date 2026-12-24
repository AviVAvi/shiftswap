using Microsoft.AspNetCore.Identity;

namespace ShiftSwap.Infrastructure;

/// <summary>Login only. Everything about the person at work lives on <c>Employee</c>.</summary>
public class AppUser : IdentityUser<Guid>;
