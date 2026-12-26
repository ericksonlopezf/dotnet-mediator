// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using AwesomeAssertions;
using EricksonLopez.Validation;
using Xunit;

namespace EricksonLopez.Validation.Tests;

public sealed class ValidationResultTests
{
    [Fact]
    public void Success_DefaultAndStaticProperty_IsValidWithEmptyFailures()
    {
        ValidationResult fromDefault = default;
        ValidationResult fromProperty = ValidationResult.Success;

        fromDefault.IsValid.Should().BeTrue();
        fromDefault.Failures.Should().BeEmpty();
        fromProperty.IsValid.Should().BeTrue();
        fromProperty.Failures.Should().BeEmpty();
        fromDefault.Should().Be(fromProperty);
        fromDefault.GetHashCode().Should().Be(0);
    }

    [Fact]
    public void Constructor_EmptyCollection_IsValid()
    {
        var result = new ValidationResult(Array.Empty<ValidationFailure>());

        result.IsValid.Should().BeTrue();
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_NullCollection_ThrowsArgumentNullException()
    {
        var act = () => new ValidationResult(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("failures");
    }

    [Fact]
    public void Constructor_MutatingSourceListAfterConstruction_DoesNotMutateResult()
    {
        var source = new List<ValidationFailure>
        {
            new("Name", "Name is required.")
        };

        var result = new ValidationResult(source);
        source.Add(new ValidationFailure("Age", "Age is invalid."));

        result.IsValid.Should().BeFalse();
        result.Failures.Should().HaveCount(1);
        result.Failures[0].PropertyName.Should().Be("Name");
    }

    [Fact]
    public void FailureParams_NullArray_ThrowsArgumentNullException()
    {
        ValidationFailure[] failures = null!;
        var act = () => ValidationResult.Failure(failures);

        act.Should().Throw<ArgumentNullException>().WithParameterName("failures");
    }

    [Fact]
    public void FailureParams_EmptyArray_ThrowsArgumentException()
    {
        var act = () => ValidationResult.Failure(Array.Empty<ValidationFailure>());

        act.Should().Throw<ArgumentException>()
            .WithParameterName("failures")
            .WithMessage("*At least one validation failure is required.*");
    }

    [Fact]
    public void FailureList_NullCollection_ThrowsArgumentNullException()
    {
        IReadOnlyList<ValidationFailure> failures = null!;
        var act = () => ValidationResult.Failure(failures);

        act.Should().Throw<ArgumentNullException>().WithParameterName("failures");
    }

    [Fact]
    public void FailureList_EmptyCollection_ThrowsArgumentException()
    {
        IReadOnlyList<ValidationFailure> failures = new List<ValidationFailure>();
        var act = () => ValidationResult.Failure(failures);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("failures")
            .WithMessage("*At least one validation failure is required.*");
    }

    [Fact]
    public void Failure_ValidFailures_ReturnsInvalidResult()
    {
        var f1 = new ValidationFailure("Name", "Name is required.", "Order.Name");
        var f2 = new ValidationFailure("Total", "Total must be positive.", "Order.Total", -5m);

        var result = ValidationResult.Failure(f1, f2);

        result.IsValid.Should().BeFalse();
        result.Failures.Should().HaveCount(2);
        result.Failures[0].Should().Be(f1);
        result.Failures[1].Should().Be(f2);
    }

    [Fact]
    public void FailureList_ValidFailures_ReturnsInvalidResult()
    {
        IReadOnlyList<ValidationFailure> list = new List<ValidationFailure>
        {
            new("Sku", "SKU is required.")
        };

        var result = ValidationResult.Failure(list);

        result.IsValid.Should().BeFalse();
        result.Failures.Should().ContainSingle().Which.PropertyName.Should().Be("Sku");
    }

    [Fact]
    public void Equality_SameSequence_ReturnsTrueAndMatchingHashCode()
    {
        var left = ValidationResult.Failure(
            new ValidationFailure("A", "ErrA", "C1"),
            new ValidationFailure("B", "ErrB", "C2"));
        var right = ValidationResult.Failure(
            new ValidationFailure("A", "ErrA", "C1"),
            new ValidationFailure("B", "ErrB", "C2"));

        left.Should().Be(right);
        left.GetHashCode().Should().Be(right.GetHashCode());
        (left == right).Should().BeTrue();
        (left != right).Should().BeFalse();
    }

    [Fact]
    public void Equality_DifferentCountOrContent_ReturnsFalse()
    {
        var one = ValidationResult.Failure(new ValidationFailure("A", "ErrA"));
        var two = ValidationResult.Failure(new ValidationFailure("A", "ErrA"), new ValidationFailure("B", "ErrB"));
        var different = ValidationResult.Failure(new ValidationFailure("A", "Other"));

        one.Should().NotBe(two);
        one.Should().NotBe(different);
        one.GetHashCode().Should().NotBe(two.GetHashCode());
        one.GetHashCode().Should().NotBe(different.GetHashCode());
        (one != two).Should().BeTrue();
    }
}
