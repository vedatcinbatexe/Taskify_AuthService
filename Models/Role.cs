namespace AuthService.Models;

public class Role
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty; // "Admin", "Member", "Guest"
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}