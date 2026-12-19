using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace SaferKiosk.Core;

/// <summary>
/// SQLite user store. In LAN mode this database must be hosted by the server;
/// clients must use the HTTP API and must never open the server's DB file over SMB.
/// </summary>
public sealed class UserDatabase
{
    private readonly string _connectionString;

    public UserDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        }.ToString();
        Initialize();
    }

    private SqliteConnection Open() => new(_connectionString);

    private void Initialize()
    {
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA foreign_keys=ON;
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserName TEXT NOT NULL COLLATE NOCASE UNIQUE,
                DisplayName TEXT NOT NULL,
                PasswordHash TEXT NOT NULL,
                PasswordSalt TEXT NOT NULL,
                Role TEXT NOT NULL DEFAULT 'User',
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAt TEXT NOT NULL,
                LastLoginAt TEXT NULL
            );
            CREATE TABLE IF NOT EXISTS AuditLog (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NULL,
                Action TEXT NOT NULL,
                MachineName TEXT NOT NULL,
                OccurredAt TEXT NOT NULL,
                FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS IX_AuditLog_OccurredAt ON AuditLog(OccurredAt);
            """;
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<UserRecord> GetUsers()
    {
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,UserName,DisplayName,Role,IsActive,CreatedAt,LastLoginAt FROM Users ORDER BY DisplayName COLLATE NOCASE;";
        using var reader = command.ExecuteReader();
        var users = new List<UserRecord>();
        while (reader.Read())
        {
            users.Add(new UserRecord(
                reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetInt64(4) == 1,
                DateTimeOffset.Parse(reader.GetString(5)),
                reader.IsDBNull(6) ? null : DateTimeOffset.Parse(reader.GetString(6))));
        }
        return users;
    }

    public long CreateUser(CreateUserRequest request)
    {
        Validate(request.UserName, request.DisplayName, request.Password, request.Role);
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(request.Password, salt, 210_000, HashAlgorithmName.SHA256, 32);
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Users(UserName,DisplayName,PasswordHash,PasswordSalt,Role,CreatedAt)
            VALUES($user,$display,$hash,$salt,$role,$created);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$user", request.UserName.Trim());
        command.Parameters.AddWithValue("$display", request.DisplayName.Trim());
        command.Parameters.AddWithValue("$hash", Convert.ToBase64String(hash));
        command.Parameters.AddWithValue("$salt", Convert.ToBase64String(salt));
        command.Parameters.AddWithValue("$role", request.Role.Trim());
        command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O"));
        return (long)command.ExecuteScalar()!;
    }

    public bool VerifyLogin(string userName, string password)
    {
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,PasswordHash,PasswordSalt FROM Users WHERE UserName=$user AND IsActive=1;";
        command.Parameters.AddWithValue("$user", userName.Trim());
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return false;
        var id = reader.GetInt64(0);
        var expected = Convert.FromBase64String(reader.GetString(1));
        var salt = Convert.FromBase64String(reader.GetString(2));
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(expected, actual)) return false;
        reader.Close();
        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE Users SET LastLoginAt=$time WHERE Id=$id; INSERT INTO AuditLog(UserId,Action,MachineName,OccurredAt) VALUES($id,'Login',$machine,$time);";
        update.Parameters.AddWithValue("$id", id);
        update.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToString("O"));
        update.Parameters.AddWithValue("$machine", Environment.MachineName);
        update.ExecuteNonQuery();
        return true;
    }

    public bool UpdateUser(long id, UpdateUserRequest request)
    {
        Validate(request.DisplayName, request.Role);
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Users SET DisplayName=$display,Role=$role,IsActive=$active WHERE Id=$id;";
        command.Parameters.AddWithValue("$display", request.DisplayName.Trim());
        command.Parameters.AddWithValue("$role", request.Role.Trim());
        command.Parameters.AddWithValue("$active", request.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SetPassword(long id, string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            throw new ArgumentException("Password must contain at least 10 characters.", nameof(password));
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Users SET PasswordHash=$hash,PasswordSalt=$salt WHERE Id=$id;";
        command.Parameters.AddWithValue("$hash", Convert.ToBase64String(hash));
        command.Parameters.AddWithValue("$salt", Convert.ToBase64String(salt));
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool DeleteUser(long id)
    {
        using var connection = Open();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Users WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    private static void Validate(string userName, string displayName, string password, string role)
    {
        Validate(userName, displayName, role);
        if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            throw new ArgumentException("Password must contain at least 10 characters.");
    }

    private static void Validate(string userName, string displayName, string role)
    {
        if (string.IsNullOrWhiteSpace(userName) || userName.Length > 80)
            throw new ArgumentException("User name is required and must be at most 80 characters.");
        Validate(displayName, role);
    }

    private static void Validate(string displayName, string role)
    {
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 100)
            throw new ArgumentException("Display name is required and must be at most 100 characters.");
        if (string.IsNullOrWhiteSpace(role) || role.Length > 40)
            throw new ArgumentException("Role is required and must be at most 40 characters.");
    }
}
