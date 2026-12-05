using System.ComponentModel.DataAnnotations;

namespace Housing.Api.Messaging;

internal sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    [Required(AllowEmptyStrings = false)]
    public string QualifiedTopic { get; set; } = "";

    [Required(AllowEmptyStrings = false)]
    public string AllocationsTopic { get; set; } = "";
}
