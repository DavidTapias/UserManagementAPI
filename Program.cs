using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// --------------------
// Middlewares (error -> auth -> logging)
// --------------------
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        var errorResponse = new { error = "Internal Server Error", details = ex.Message };
        await context.Response.WriteAsync(JsonSerializer.Serialize(errorResponse));
    }
});

app.Use(async (context, next) =>
{
    if (!context.Request.Headers.TryGetValue("Authorization", out var token) || token != "Bearer VALID_TOKEN")
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Unauthorized" }));
        return;
    }

    await next();
});

app.Use(async (context, next) =>
{
    await next();
    Console.WriteLine($"[LOG] {context.Request.Method} {context.Request.Path} => {context.Response.StatusCode}");
});

// --------------------
// Endpoints
// --------------------
var users = new List<User>();

app.MapGet("/users", () =>
{
    try
    {
        return Results.Ok(users.AsReadOnly());
    }
    catch (Exception ex)
    {
        return Results.Problem($"An error occurred while retrieving users: {ex.Message}");
    }
});

app.MapPost("/users", (User newUser) =>
{
    try
    {
        if (users.Exists(u => u.Id == newUser.Id))
            return Results.BadRequest($"User with Id {newUser.Id} already exists.");

        if (string.IsNullOrWhiteSpace(newUser.Name) || newUser.Name.Length < 2)
            return Results.BadRequest("Name cannot be empty and must be a valid string.");

        if (string.IsNullOrWhiteSpace(newUser.Email) || !Helper.IsValidEmail(newUser.Email))
            return Results.BadRequest("Email cannot be empty and must have a valid format.");

        if (!Helper.IsUniqueEmail(newUser.Email, users))
            return Results.BadRequest("Email must be unique. This email already exists.");

        users.Add(newUser);
        return Results.Created($"/users/{newUser.Id}", newUser);
    }
    catch (Exception ex)
    {
        return Results.Problem($"An error occurred while creating the user: {ex.Message}");
    }
});

app.MapPut("/users", (User updatedUser) =>
{
    try
    {
        var index = users.FindIndex(u => u.Id == updatedUser.Id);
        if (index == -1)
            return Results.NotFound($"User with Id {updatedUser.Id} not found.");

        if (string.IsNullOrWhiteSpace(updatedUser.Name) || updatedUser.Name.Length < 2)
            return Results.BadRequest("Name cannot be empty and must be a valid string.");

        if (string.IsNullOrWhiteSpace(updatedUser.Email) || !Helper.IsValidEmail(updatedUser.Email))
            return Results.BadRequest("Email cannot be empty and must have a valid format.");

        if (!Helper.IsUniqueEmail(updatedUser.Email, users, updatedUser.Id))
            return Results.BadRequest("Email must be unique. This email already exists.");

        users[index] = updatedUser;
        return Results.Ok(updatedUser);
    }
    catch (Exception ex)
    {
        return Results.Problem($"An error occurred while updating the user: {ex.Message}");
    }
});

app.MapDelete("/users", (int id) =>
{
    try
    {
        var user = users.Find(u => u.Id == id);
        if (user is null)
            return Results.NotFound($"User with Id {id} not found.");

        users.Remove(user);
        return Results.NoContent();
    }
    catch (Exception ex)
    {
        return Results.Problem($"An error occurred while deleting the user: {ex.Message}");
    }
});

app.Run();

// --------------------
// User class definition
// --------------------
public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

// --------------------
// Helper class
// --------------------
public class Helper
{
    public static bool IsValidEmail(string email)
    {
        var emailRegex = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
        return Regex.IsMatch(email, emailRegex, RegexOptions.IgnoreCase);
    }

    public static bool IsUniqueEmail(string email, List<User> users, int? currentUserId = null)
    {
        // Si currentUserId está definido, permite que el usuario mantenga su propio email al actualizar
        return !users.Exists(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase) && u.Id != currentUserId);
    }
}