using AuthService.Data;
using AuthService.Messaging;
using AuthService.Models;
using AuthService.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IJwtService _jwt;
    private readonly IMessagePublisher _publisher;

    public AuthService(AppDbContext db, IJwtService jwt, IMessagePublisher publisher)
    {
        _db = db;
        _jwt = jwt;
        _publisher = publisher;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        if (await _db.Users.AnyAsync(u => u.Email == request.Email))
            throw new Exception("Email already in use.");

        if (await _db.Users.AnyAsync(u => u.Username == request.Username))
            throw new Exception("Username already taken.");

        var user = new User
        {
            Username = request.Username,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = request.Email,
            DateOfBirth = request.DateOfBirth,
            PhoneNumber = request.PhoneNumber,
            Address = request.Address,
            City = request.City,
            PostalCode = request.PostalCode,
            Country = request.Country,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password)
        };

        await _db.Users.AddAsync(user);
        await _db.SaveChangesAsync();

        var memberRole = await _db.Roles.FirstAsync(r => r.Name == "Member");
        _db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = memberRole.Id });
        await _db.SaveChangesAsync();

        var roles = new List<string> { memberRole.Name };
        var accessToken = _jwt.GenerateAccessToken(user, roles);
        var refreshToken = _jwt.GenerateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            Token = refreshToken,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        });
        await _db.SaveChangesAsync();

        await _publisher.PublishAsync("user.registered", new
        {
            userId = user.Id,
            email = user.Email,
            roles
        });

        return MapToAuthResponse(user, accessToken, refreshToken, roles);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == request.Email)
            ?? throw new Exception("Invalid credentials.");

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new Exception("Invalid credentials.");

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        var accessToken = _jwt.GenerateAccessToken(user, roles);
        var refreshToken = _jwt.GenerateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            Token = refreshToken,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        });
        await _db.SaveChangesAsync();

        await _publisher.PublishAsync("user.loggedin", new
        {
            userId = user.Id,
            timestamp = DateTime.UtcNow
        });

        return MapToAuthResponse(user, accessToken, refreshToken, roles);
    }

    public async Task<AuthResponse> RefreshTokenAsync(string refreshToken)
    {
        var token = await _db.RefreshTokens
            .Include(rt => rt.User)
            .ThenInclude(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(rt => rt.Token == refreshToken)
            ?? throw new Exception("Invalid refresh token.");

        if (token.IsRevoked)
            throw new Exception("Refresh token has been revoked.");

        if (token.ExpiresAt < DateTime.UtcNow)
            throw new Exception("Refresh token has expired.");

        token.IsRevoked = true;

        var roles = token.User.UserRoles.Select(ur => ur.Role.Name).ToList();
        var newAccessToken = _jwt.GenerateAccessToken(token.User, roles);
        var newRefreshToken = _jwt.GenerateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            Token = newRefreshToken,
            UserId = token.UserId,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        });
        await _db.SaveChangesAsync();

        return MapToAuthResponse(token.User, newAccessToken, newRefreshToken, roles);
    }

    public async Task RevokeTokenAsync(string refreshToken)
    {
        var token = await _db.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.Token == refreshToken)
            ?? throw new Exception("Invalid refresh token.");

        token.IsRevoked = true;
        await _db.SaveChangesAsync();
    }

    // ─── Private Helpers ─────────────────────────────────────────────
    private static AuthResponse MapToAuthResponse(User user, string accessToken, string refreshToken, List<string> roles)
    {
        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            UserId = user.Id,
            Username = user.Username,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Country = user.Country,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address,
            City = user.City,
            PostalCode = user.PostalCode,
            ProfilePictureUrl = user.ProfilePictureUrl,
            Bio = user.Bio,
            WebsiteUrl = user.WebsiteUrl,
            LinkedInUrl = user.LinkedInUrl,
            GitHubUrl = user.GitHubUrl,
            Roles = roles
        };
    }
}