namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Hashes and verifies user passwords. Implemented with PBKDF2 in Infrastructure.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
