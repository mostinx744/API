using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<UserStore>();
var app = builder.Build();

var users = app.MapGroup("/api/users");

users.MapGet("/", (UserStore store) => Results.Ok(store.All()));
users.MapGet("/{id:int}", (int id, UserStore store) =>
    store.Get(id) is { } user ? Results.Ok(user) : Results.NotFound());

users.MapPost("/", (UserInput input, UserStore store) =>
{
    var errors = Validate(input);
    if (errors.Count > 0) return Results.ValidationProblem(errors);
    var user = store.Create(input);
    return Results.Created($"/api/users/{user.Id}", user);
});

users.MapPut("/{id:int}", (int id, UserInput input, UserStore store) =>
{
    var errors = Validate(input);
    if (errors.Count > 0) return Results.ValidationProblem(errors);
    return store.Update(id, input) is { } user ? Results.Ok(user) : Results.NotFound();
});

users.MapDelete("/{id:int}", (int id, UserStore store) =>
    store.Delete(id) ? Results.NoContent() : Results.NotFound());

app.Run();

static Dictionary<string, string[]> Validate(UserInput input)
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(input.Name)) errors["name"] = ["Name is required."];
    if (string.IsNullOrWhiteSpace(input.Email) || !new EmailAddressAttribute().IsValid(input.Email))
        errors["email"] = ["A valid email address is required."];
    if (string.IsNullOrWhiteSpace(input.Department)) errors["department"] = ["Department is required."];
    return errors;
}

public record User(int Id, string Name, string Email, string Department);
public record UserInput(string? Name, string? Email, string? Department);

public sealed class UserStore
{
    private readonly ConcurrentDictionary<int, User> _users = new();
    private int _nextId;
    public IEnumerable<User> All() => _users.Values.OrderBy(u => u.Id).ToArray();
    public User? Get(int id) => _users.TryGetValue(id, out var user) ? user : null;
    public User Create(UserInput input)
    {
        var id = Interlocked.Increment(ref _nextId);
        var user = new User(id, input.Name!.Trim(), input.Email!.Trim(), input.Department!.Trim());
        _users[id] = user;
        return user;
    }
    public User? Update(int id, UserInput input)
    {
        while (_users.TryGetValue(id, out var existing))
        {
            var updated = new User(id, input.Name!.Trim(), input.Email!.Trim(), input.Department!.Trim());
            if (_users.TryUpdate(id, updated, existing)) return updated;
        }
        return null;
    }
    public bool Delete(int id) => _users.TryRemove(id, out _);
}
