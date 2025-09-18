using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using FluentValidation;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Enable logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var app = builder.Build();

// In-memory list to store users
var users = new List<User>();

// In-memory credentials (for demo purposes)
var validApiKeys = new List<string> { "secret-key-123", "admin-key-456" };

// 🔐 Authentication Middleware
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

    // Log request info
    logger.LogInformation("Incoming request: {Method} {Path}", context.Request.Method, context.Request.Path);

    // Skip auth for public endpoints
    if (context.Request.Path.StartsWithSegments("/login") || context.Request.Path == "/")
    {
        await next();
        return;
    }

    // Check for API key in header
    var apiKey = context.Request.Headers["X-API-Key"].FirstOrDefault();
    if (string.IsNullOrEmpty(apiKey) || !validApiKeys.Contains(apiKey))
    {
        logger.LogWarning("Unauthorized access attempt to {Path}", context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsync("Unauthorized");
        return;
    }

    await next();
});

// 🌐 Public endpoint
app.MapGet("/", () => "Welcome to the User Management API!");

// 🔐 Login endpoint (returns a dummy API key)
app.MapPost("/login", (LoginDto login, ILogger<Program> logger) =>
{
    // Dummy check
    if (login.Username == "admin" && login.Password == "1234")
    {
        logger.LogInformation("User {Username} logged in", login.Username);
        return Results.Ok(new { ApiKey = "admin-key-456" });
    }

    logger.LogWarning("Failed login attempt for user: {Username}", login.Username);
    return Results.Unauthorized();
});

// GET: Retrieve all users
app.MapGet("/users", () => users);

// GET: Retrieve a user by ID
app.MapGet("/users/{id}", (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    return user is not null ? Results.Ok(user) : Results.NotFound();
});

// POST: Add a new user
app.MapPost("/users", (User newUser, ILogger<Program> logger) =>
{
    newUser.Id = users.Count > 0 ? users.Max(u => u.Id) + 1 : 1;
    users.Add(newUser);
    logger.LogInformation("User created: {Username}", newUser.Username);
    return Results.Created($"/users/{newUser.Id}", newUser);
});

// PUT: Update an existing user
app.MapPut("/users/{id}", (int id, User updatedUser, ILogger<Program> logger) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound();

    user.Username = updatedUser.Username;
    user.Email = updatedUser.Email;
    user.FullName = updatedUser.FullName;
    user.Age = updatedUser.Age;

    logger.LogInformation("User updated: {Username}", user.Username);
    return Results.Ok(user);
});

// DELETE: Remove a user by ID
app.MapDelete("/users/{id}", (int id, ILogger<Program> logger) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound();

    users.Remove(user);
    logger.LogInformation("User deleted: {Username}", user.Username);
    return Results.NoContent();
});

app.Run();

// Models
public record User
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public required int Age { get; set; }
}

record LoginDto(string Username, string Password);


public class UserDtoValidator : AbstractValidator<User>
{
    public UserDtoValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Username).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Email).EmailAddress();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Age).InclusiveBetween(18, 100);
    }
}