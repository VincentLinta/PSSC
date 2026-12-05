using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Housing.Api.Authentication;

internal sealed class LocalAccessOptions
{
    public const string SectionName = "LocalAccess";

    [MinLength(1)]
    public List<LocalIdentity> Identities { get; set; } = [];

    public bool IsValid() => Identities.All(identity => identity.Id != Guid.Empty
            && LocalRoles.IsKnown(identity.Role) && identity.Token.Length >= 32 && !identity.Token.Any(char.IsWhiteSpace))
        && Identities.Select(identity => identity.Token).Distinct(StringComparer.Ordinal).Count() == Identities.Count;
}

internal sealed class LocalIdentity
{
    public Guid Id { get; set; }
    public string Role { get; set; } = "";
    public string Token { get; set; } = "";
}

internal static class LocalRoles
{
    public const string Student = "Student";
    public const string Administrator = "Administrator";
    public const string Committee = "Committee";
    public const string PaymentSystem = "PaymentSystem";

    public static bool IsKnown(string role) => role is Student or Administrator or Committee or PaymentSystem;

    public static Guid Subject(ClaimsPrincipal caller) =>
        Guid.Parse(caller.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The authenticated caller has no local subject."));

    public static Guid? StudentFilter(ClaimsPrincipal caller) => caller.IsInRole(Student) ? Subject(caller) : null;
}
