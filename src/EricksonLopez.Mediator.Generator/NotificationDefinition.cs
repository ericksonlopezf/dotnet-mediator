// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Represents the discovered metadata for a notification type and its associated handlers and behaviors using symbol-free value records.
/// </summary>
/// <param name="NotificationType">The fully qualified type name representing the notification.</param>
/// <param name="Behaviors">The collection of pipeline behavior fully qualified type names applied to this notification.</param>
/// <param name="PublishStrategy">The execution strategy name used when publishing the notification.</param>
/// <param name="Handlers">The collection of discovered notification handlers.</param>
/// <param name="NotificationSafeName">The identifier-safe name for synthesized structs.</param>
public record NotificationDefinition(
    string NotificationType,
    EquatableArray<string> Behaviors,
    string PublishStrategy,
    EquatableArray<HandlerDefinition> Handlers,
    string? NotificationSafeName = null
);
