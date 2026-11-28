namespace ShopManagement.Api.Features.Notifications.DTOs;

public record NotificationDto(int Id, string Type, string Title, string? Body, string? Link, bool IsRead, DateTime CreatedAt);

public record NotificationList(IReadOnlyList<NotificationDto> Items, int Unread);

public record WeeklyAlertSummary(int Id, DateOnly WeekEnding, int CustomerCount, decimal TotalOutstanding, decimal TotalOverdue, DateTime GeneratedAt);

public record WeeklyAlertLineDto(int CustomerId, string CustomerName, string Mobile, decimal Outstanding, decimal Overdue,
    DateOnly OldestUnpaidDate, int DaysSinceOldest, DateTime? LastPaymentDate, decimal CurrentOutstanding, IReadOnlyList<string> Products);

public record WeeklyAlertDetail(int Id, DateOnly WeekEnding, int CustomerCount, decimal TotalOutstanding, decimal TotalOverdue,
    DateTime GeneratedAt, IReadOnlyList<WeeklyAlertLineDto> Lines);

public record BulkReminderResult(int Sent, int Failed);
