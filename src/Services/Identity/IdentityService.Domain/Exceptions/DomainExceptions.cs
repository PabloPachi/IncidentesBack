namespace IdentityService.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

public sealed class ConflictException(string message) : Exception(message);