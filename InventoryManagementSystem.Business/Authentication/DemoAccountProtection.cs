using Microsoft.Extensions.Configuration;

namespace InventoryManagementSystem.Business.Authentication;

public static class DemoAccountProtection
{
    private static readonly HashSet<string> DefaultDemoEmails = new(StringComparer.OrdinalIgnoreCase)
    {
        "user@gmail.com",
        "admin.demo@apexinventory.example",
        "manager.demo@apexinventory.example",
        "member.demo@apexinventory.example",
        "employee.demo@apexinventory.example"
    };

    public static bool IsProtectedDemoEmail(string? email, IConfiguration? configuration = null)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        string trimmed = email.Trim();
        if (configuration is not null)
        {
            var configuredSection = configuration.GetSection("DemoProtection:ProtectedEmails");
            foreach (var child in configuredSection.GetChildren())
            {
                if (!string.IsNullOrWhiteSpace(child.Value) &&
                    string.Equals(child.Value.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            string? rawList = configuration["DemoProtection:ProtectedEmails"];
            if (!string.IsNullOrWhiteSpace(rawList))
            {
                foreach (var item in rawList.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
        }

        return DefaultDemoEmails.Contains(trimmed);
    }
}
