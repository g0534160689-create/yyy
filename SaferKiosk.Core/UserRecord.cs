namespace SaferKiosk.Core;

public sealed record UserRecord(
    long Id,
    string UserName,
    string DisplayName,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public sealed record CreateUserRequest(
    string UserName,
    string DisplayName,
    string Password,
    string Role = "User");

public sealed record UpdateUserRequest(
    string DisplayName,
    string Role,
    bool IsActive);
