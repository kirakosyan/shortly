namespace Shortly.Api.Contracts;

public sealed record DomainResponse(Guid Id, string Domain, bool IsDefault);
