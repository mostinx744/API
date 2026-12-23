using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<UserStore>();
builder.Services.AddProblemDetails();
var app = builder.Build();

// Centralized exception boundary: log details, return a safe generic response.
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ApiErrors");
    var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    logger.LogError(exception, "Unhandled API exception");
    context.Response.StatusCode = 500;
    await Results.Problem(title: "An unexpected error occurred", statusCode: 500)
        .ExecuteAsync(context);
}));

// Order requested: exception handling -> token authentication -> request/response logging.
// Auth failures are logged here because they short-circuit before the logging middleware.
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("TokenAuthentication");
    var expected = Environment.GetEnvironmentVariable("USER_API_TOKEN");
    var authorization = context.Request.Headers.Authorization.ToString();
    var supplied = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        ? authorization[7..].Trim() : "";
    var valid = !string.IsNullOrWhiteSpace(expected) && !string.IsNullOrWhiteSpace(supplied)
        && FixedTimeEquals(supplied, expected);
    if (!valid)
    {
        logger.LogWarning("{Method} {Path} -> 401 Unauthorized", context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized." });
        return;
    }
    await next(context);
});

app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RequestAudit");
    var watch = Stopwatch.StartNew();
    try { await next(context); }
    finally
    {
        watch.Stop();
        logger.LogInformation("{Method} {Path} -> {StatusCode} in {ElapsedMs}ms",
            context.Request.Method, context.Request.Path, context.Response.StatusCode, watch.ElapsedMilliseconds);
    }
});

var users = app.MapGroup("/api/users");
users.MapGet("/", (int? page, int? pageSize, UserStore store) =>
{
    if (page is < 1 || pageSize is < 1 or > 100)
        return Results.BadRequest(new { error = "page must be positive and pageSize must be between 1 and 100." });
    return Results.Ok(store.All(page ?? 1, pageSize ?? 20));
});
users.MapGet("/{id:int}", (int id, UserStore store) =>
    store.Get(id) is { } user ? Results.Ok(user) : Results.NotFound());
users.MapPost("/", (UserInput input, UserStore store) =>
{
    var errors = Validate(input);
    if (errors.Count > 0) return Results.ValidationProblem(errors);
    var user = store.Create(input);
    return user is null ? Results.Conflict(new { error = "Email already exists." })
        : Results.Created($"/api/users/{user.Id}", user);
});
users.MapPut("/{id:int}", (int id, UserInput input, UserStore store) =>
{
    var errors = Validate(input);
    if (errors.Count > 0) return Results.ValidationProblem(errors);
    var outcome = store.Update(id, input);
    return outcome.Status switch
    {
        UpdateStatus.NotFound => Results.NotFound(),
        UpdateStatus.Duplicate => Results.Conflict(new { error = "Email already exists." }),
        _ => Results.Ok(outcome.User)
    };
});
users.MapDelete("/{id:int}", (int id, UserStore store) =>
    store.Delete(id) ? Results.NoContent() : Results.NotFound());
app.Run();

static Dictionary<string, string[]> Validate(UserInput input)
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100)
        errors["name"] = ["Name must contain 1 to 100 characters."];
    if (string.IsNullOrWhiteSpace(input.Email) || input.Email.Trim().Length > 254 ||
        !new EmailAddressAttribute().IsValid(input.Email.Trim()))
        errors["email"] = ["A valid email address of at most 254 characters is required."];
    if (string.IsNullOrWhiteSpace(input.Department) || input.Department.Trim().Length > 100)
        errors["department"] = ["Department must contain 1 to 100 characters."];
    return errors;
}


static bool FixedTimeEquals(string supplied, string expected)
{
    // Hash both inputs to equal-sized buffers before constant-time comparison.
    var left = SHA256.HashData(Encoding.UTF8.GetBytes(supplied));
    var right = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
    return CryptographicOperations.FixedTimeEquals(left, right);
}

public record User(int Id, string Name, string Email, string Department);
public record UserInput(string? Name, string? Email, string? Department);
public enum UpdateStatus { Success, NotFound, Duplicate }
public record UpdateOutcome(UpdateStatus Status, User? User = null);

public sealed class UserStore
{
    private readonly object _gate = new();
    private readonly Dictionary<int, User> _users = new();
    private readonly HashSet<string> _emails = new(StringComparer.OrdinalIgnoreCase);
    private int _nextId;

    public object All(int page, int pageSize)
    {
        lock (_gate)
        {
            var total = _users.Count;
            var offset = ((long)page - 1) * pageSize;
            var items = offset >= total ? Array.Empty<User>() : _users.Values
                .OrderBy(u => u.Id).Skip((int)offset).Take(pageSize).ToArray();
            return new { page, pageSize, total, items };
        }
    }
    public User? Get(int id)
    {
        lock (_gate) return _users.GetValueOrDefault(id);
    }
    public User? Create(UserInput input)
    {
        lock (_gate)
        {
            var email = input.Email!.Trim();
            if (!_emails.Add(email)) return null;
            var user = new User(++_nextId, input.Name!.Trim(), email, input.Department!.Trim());
            _users.Add(user.Id, user);
            return user;
        }
    }
    public UpdateOutcome Update(int id, UserInput input)
    {
        lock (_gate)
        {
            if (!_users.TryGetValue(id, out var previous)) return new(UpdateStatus.NotFound);
            var email = input.Email!.Trim();
            if (!string.Equals(previous.Email, email, StringComparison.OrdinalIgnoreCase) && _emails.Contains(email))
                return new(UpdateStatus.Duplicate);
            _emails.Remove(previous.Email);
            _emails.Add(email);
            var updated = new User(id, input.Name!.Trim(), email, input.Department!.Trim());
            _users[id] = updated;
            return new(UpdateStatus.Success, updated);
        }
    }
    public bool Delete(int id)
    {
        lock (_gate)
        {
            if (!_users.Remove(id, out var user)) return false;
            _emails.Remove(user.Email);
            return true;
        }
    }
}
