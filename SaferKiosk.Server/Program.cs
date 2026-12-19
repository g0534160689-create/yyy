using SaferKiosk.Core;

var builder = WebApplication.CreateBuilder(args);
var databasePath = builder.Configuration["Database:Path"];
if (string.IsNullOrWhiteSpace(databasePath))
    databasePath = Path.Combine(builder.Environment.ContentRootPath, "data", "saferkiosk.db");

builder.Services.AddSingleton(new UserDatabase(databasePath));
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(builder.Configuration.GetSection("Network:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
          .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "SaferKiosk.Server" }));
app.MapGet("/api/users", (UserDatabase db) => Results.Ok(db.GetUsers()));

app.MapPost("/api/users", (CreateUserRequest request, UserDatabase db) =>
{
    try { return (IResult)Results.Created("/api/users", new { id = db.CreateUser(request) }); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
    catch (Microsoft.Data.Sqlite.SqliteException ex) when (ex.SqliteErrorCode == 19)
    { return Results.Conflict(new { error = "שם המשתמש כבר קיים." }); }
});

app.MapPut("/api/users/{id:long}", (long id, UpdateUserRequest request, UserDatabase db) =>
{
    try { return (IResult)(db.UpdateUser(id, request) ? Results.NoContent() : Results.NotFound()); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
});

app.MapPut("/api/users/{id:long}/password", (long id, PasswordChangeRequest request, UserDatabase db) =>
{
    try { return (IResult)(db.SetPassword(id, request.Password) ? Results.NoContent() : Results.NotFound()); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
});

app.MapDelete("/api/users/{id:long}", (long id, UserDatabase db) =>
    (IResult)(db.DeleteUser(id) ? Results.NoContent() : Results.NotFound()));

app.MapPost("/api/login", (LoginRequest request, UserDatabase db) =>
    db.VerifyLogin(request.UserName, request.Password)
        ? Results.Ok(new { authenticated = true })
        : Results.Unauthorized());

app.Run();

public sealed record LoginRequest(string UserName, string Password);
public sealed record PasswordChangeRequest(string Password);
