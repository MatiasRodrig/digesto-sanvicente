namespace DigestoSanVicente.Api.Data;

public sealed class ConflictException(string message) : Exception(message);
