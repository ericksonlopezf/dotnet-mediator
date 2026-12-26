// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Represents the metadata of a discovered pipeline behavior and its service lifetime using symbol-free value records.
/// </summary>
/// <param name="BehaviorType">The fully qualified type name representing the pipeline behavior.</param>
/// <param name="Lifetime">The configured dependency injection lifetime for the behavior.</param>
public record BehaviorDefinition(
    string BehaviorType,
    string Lifetime
);
