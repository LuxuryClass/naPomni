using System.ComponentModel.DataAnnotations;
using Reminders.Core.Utils;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public abstract class ReminderSettingsRequest
{
    [Required(ErrorMessage = "Укажите название напоминания.")]
    [MaxLength(ValidationLimits.ReminderTitleMaxLength, ErrorMessage = "Название должно содержать до {1} символов.")]
    public string Title { get; set; } = null!;

    [MaxLength(ValidationLimits.ReminderDescriptionMaxLength, ErrorMessage = "Описание должно содержать до {1} символов.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Укажите дату и время напоминания.")]
    public DateTime? StartLocal { get; set; }

    [Required(ErrorMessage = "Укажите часовой пояс.")]
    public string TimeZoneId { get; set; } = null!;

    [EnumDataType(typeof(RepeatUnit), ErrorMessage = "Указана неизвестная единица повтора.")]
    public RepeatUnit? RepeatUnit { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Интервал повтора должен быть положительным.")]
    public int? RepeatEvery { get; set; }
}

public class ReminderCreateRequest : ReminderSettingsRequest { }

public class ReminderUpdateRequest : ReminderSettingsRequest
{
    [Required(ErrorMessage = "Укажите версию напоминания.")]
    public uint? Version { get; set; }
}

public class ReminderCompletionRequest
{
    [Required(ErrorMessage = "Укажите дату повторения.")]
    public DateOnly? OccurrenceDate { get; set; }

    [Required(ErrorMessage = "Укажите версию напоминания.")]
    public uint? Version { get; set; }
}

public class ReminderResponse
{
    public Guid ReminderId { get; set; }
    public Guid TeamId { get; set; }
    public Guid AuthorId { get; set; }
    public string? AuthorFirstName { get; set; }
    public string? AuthorLastName { get; set; }
    public string? AuthorEmail { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public DateTime StartLocal { get; set; }
    public string TimeZoneId { get; set; } = null!;
    public RepeatUnit? RepeatUnit { get; set; }
    public int? RepeatEvery { get; set; }
    public DateTime? NextFireAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public uint Version { get; set; }
    public LastDeliveryResponse? LastDelivery { get; set; }
}

public class ReminderOccurrenceResponse : ReminderResponse
{
    public required DateOnly OccurrenceDate { get; set; }
    public required DateTime ScheduledAt { get; set; }
    public required ReminderStatus Status { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class LastDeliveryResponse
{
    public Guid DeliveryId { get; set; }
    public Guid ChannelTargetId { get; set; }
    public DeliveryStatus Status { get; set; }
    public DateTime ScheduledAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? LastError { get; set; }
}
