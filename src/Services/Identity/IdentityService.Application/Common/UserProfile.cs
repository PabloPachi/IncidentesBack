namespace IdentityService.Application.Common;

public sealed record UserProfile(int UserId, string Role, IReadOnlyList<string> Menu);
