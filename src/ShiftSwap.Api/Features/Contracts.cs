using System.ComponentModel.DataAnnotations;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features;

public record PersonRef(int Id, string Name);

public record DecisionRequest([MaxLength(Limits.Comment)] string? Comment)
{
    public string? CleanComment => string.IsNullOrWhiteSpace(Comment) ? null : Comment.Trim();
}
