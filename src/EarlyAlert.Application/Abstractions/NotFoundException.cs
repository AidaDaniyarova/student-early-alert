namespace EarlyAlert.Application.Abstractions;

public sealed class NotFoundException(string entity, object key)
    : Exception($"{entity} '{key}' was not found.");
