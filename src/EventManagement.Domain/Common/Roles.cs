namespace EventManagement.Domain.Common;

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Organiser = "Organiser";
    public const string Participant = "Participant";

    public static readonly string[] All = { SuperAdmin, Organiser, Participant };
}
