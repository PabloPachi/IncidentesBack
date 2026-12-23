namespace IdentityService.Application.Common.Interfaces;

public interface IUserMenuProvider
{
    IReadOnlyList<string> GetForRole(string role);
}
