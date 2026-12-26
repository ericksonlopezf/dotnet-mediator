// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Represents the aggregated compilation model containing all discovered mediator components using symbol-free value records.
/// </summary>
/// <param name="CommandHandlers">The discovered command handlers.</param>
/// <param name="QueryHandlers">The discovered query handlers.</param>
/// <param name="NotificationHandlers">The discovered notification handlers.</param>
/// <param name="Notifications">The discovered notification definitions grouped by notification type.</param>
/// <param name="StreamHandlers">The discovered stream request handlers.</param>
/// <param name="AllBehaviors">All discovered pipeline behaviors across the compilation.</param>
/// <param name="ResultResponseTypes">All response type names implementing the result pattern.</param>
/// <param name="HasResultFactoryContract">Indicates whether IResultFactory contract is present in compilation references.</param>
/// <param name="HasValidationFailureFactoryContract">Indicates whether IValidationFailureFactory contract is present in compilation references.</param>
public record MediatorModel(
    EquatableArray<HandlerDefinition> CommandHandlers,
    EquatableArray<HandlerDefinition> QueryHandlers,
    EquatableArray<HandlerDefinition> NotificationHandlers,
    EquatableArray<NotificationDefinition> Notifications,
    EquatableArray<HandlerDefinition> StreamHandlers,
    EquatableArray<BehaviorDefinition> AllBehaviors,
    EquatableArray<string> ResultResponseTypes,
    bool HasResultFactoryContract = false,
    bool HasValidationFailureFactoryContract = false
);
