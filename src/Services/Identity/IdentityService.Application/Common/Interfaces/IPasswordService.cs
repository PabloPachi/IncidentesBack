namespace IdentityService.Application.Common.Interfaces;

public interface IPasswordService
{
    string Hash(string password);
}
