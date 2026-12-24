using ShiftSwap.Domain.Scheduling;

namespace ShiftSwap.Domain;

/// <summary>Base for every expected failure. The API maps each subclass to one HTTP status.</summary>
public abstract class DomainException(string message) : Exception(message);

/// <summary>The input can never be valid, whatever the current state (400).</summary>
public sealed class InvalidInputException(string message) : DomainException(message);

/// <summary>The person is signed in but is not the one who may do this (403).</summary>
public sealed class NotAllowedException(string message) : DomainException(message);

/// <summary>Missing, or in another team. Callers can't tell which (404).</summary>
public sealed class NotFoundException(string what) : DomainException($"{what} was not found.");

/// <summary>The request is fine but the current state rules it out (409).</summary>
public class ConflictException(string message) : DomainException(message);

/// <summary>A status move that the flow doesn't allow (409).</summary>
public sealed class InvalidStatusException(string what, object from, string action)
    : ConflictException($"{what} is {from.ToString()!.ToLowerInvariant()}, so it can't be {action}.");

/// <summary>One or more scheduling rules would be broken (409). Carries all of them.</summary>
public sealed class RulesBrokenException(IReadOnlyList<RuleViolation> violations)
    : ConflictException("This would break one or more scheduling rules.")
{
    public IReadOnlyList<RuleViolation> Violations { get; } = violations;
}
