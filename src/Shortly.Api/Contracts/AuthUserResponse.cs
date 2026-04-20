namespace Shortly.Api.Contracts;

public sealed record AuthUserResponse(
    string ObjectId,
    string DisplayName,
    string Email,
    bool IsBypassMode);
