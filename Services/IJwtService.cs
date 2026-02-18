using AuthService.Models;

namespace AuthService.Services;

public interface IJwtService
{
    string GenerateAccessToken(User user, IList<string> roles);
    string GenerateRefreshToken();
    int GetUserIdFromToken(string token);
}