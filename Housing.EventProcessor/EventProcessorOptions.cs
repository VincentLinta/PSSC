using System.ComponentModel.DataAnnotations;

namespace Housing.EventProcessor;

internal sealed class EventProcessorOptions
{
    public const string SectionName = "EventProcessor";

    [Required(AllowEmptyStrings = false)]
    public string TopicName { get; set; } = "";

    [Required(AllowEmptyStrings = false)]
    public string SubscriptionName { get; set; } = "";
}
