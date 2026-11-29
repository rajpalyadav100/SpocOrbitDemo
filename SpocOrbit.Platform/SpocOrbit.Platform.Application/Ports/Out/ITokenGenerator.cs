namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Creates opaque secrets (refresh / reset tokens) and hashes them for storage.</summary>
public interface ITokenGenerator
{
    /// <summary>Returns a new random token: the raw value (sent to the client) and its hash (stored).</summary>
    (string Raw, string Hash) CreateToken();

    /// <summary>Hashes a raw token so it can be looked up against stored hashes.</summary>
    string Hash(string raw);
}
