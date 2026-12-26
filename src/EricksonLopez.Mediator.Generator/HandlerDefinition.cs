// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Represents the metadata of a discovered mediator handler using symbol-free value records.
/// </summary>
/// <param name="HandlerType">The fully qualified type name of the handler.</param>
/// <param name="RequestType">The fully qualified type name of the request processed by the handler.</param>
/// <param name="ResponseType">The fully qualified type name of the response produced by the handler.</param>
/// <param name="Behaviors">The pipeline behavior fully qualified type names applicable to this handler.</param>
/// <param name="Lifetime">The configured dependency injection lifetime.</param>
/// <param name="Validations">The collection of property validation rules for the request.</param>
/// <param name="RequestSafeName">The identifier-safe name for synthesized structs.</param>
public record HandlerDefinition(
    string HandlerType,
    string RequestType,
    string ResponseType,
    EquatableArray<string> Behaviors,
    string Lifetime,
    EquatableArray<PropertyValidation> Validations = default,
    string? RequestSafeName = null
);
