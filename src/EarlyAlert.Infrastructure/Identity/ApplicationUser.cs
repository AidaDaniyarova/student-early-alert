using Microsoft.AspNetCore.Identity;

namespace EarlyAlert.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Tutor = "Tutor";
    public const string StudentSupport = "StudentSupport";

    public static readonly string[] All = [Admin, Tutor, StudentSupport];
}
