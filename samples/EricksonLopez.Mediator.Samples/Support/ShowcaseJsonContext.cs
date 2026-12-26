// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Sample.Support;

/// <summary>
/// Serializable validation failure DTO for Native AOT JSON output.
/// </summary>
public sealed record ValidationFailureDto(string PropertyName, string ErrorMessage, string? ErrorCode);

/// <summary>
/// Serializable validation report DTO for Native AOT JSON output.
/// </summary>
public sealed record ValidationReportDto(
    string RequestName,
    bool IsValid,
    IReadOnlyList<ValidationFailureDto> Failures,
    DateTimeOffset EvaluatedAtUtc);

/// <summary>
/// Serializable telemetry snapshot DTO for Native AOT JSON output.
/// </summary>
public sealed record TelemetrySummaryDto(
    string ActivitySourceName,
    string MeterName,
    long RequestsRecorded,
    long FailuresRecorded,
    long NotificationsRecorded);

/// <summary>
/// Source-generated Native AOT JSON serializer context for showcase DTOs.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ValidationFailureDto))]
[JsonSerializable(typeof(ValidationReportDto))]
[JsonSerializable(typeof(TelemetrySummaryDto))]
public partial class ShowcaseJsonContext : JsonSerializerContext
{
}
