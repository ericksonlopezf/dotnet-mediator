// Copyright © Erickson Lopez. MIT License.
using System;
using AwesomeAssertions;
using EricksonLopez.Validation;
using Xunit;

namespace EricksonLopez.Validation.Tests;

public sealed class ValidationFailureTests
{
    [Fact]
    public void Constructor_ValidInputs_PreservesAllProperties()
    {
        var failure = new ValidationFailure("Email", "Email is invalid.", "User.Email.Invalid", "bad@");

        failure.PropertyName.Should().Be("Email");
        failure.ErrorMessage.Should().Be("Email is invalid.");
        failure.ErrorCode.Should().Be("User.Email.Invalid");
        failure.AttemptedValue.Should().Be("bad@");
    }

    [Fact]
    public void Constructor_EmptyPropertyNameForModelError_AllowedAndPreserved()
    {
        var failure = new ValidationFailure(string.Empty, "Cross-field check failed.");

        failure.PropertyName.Should().BeEmpty();
        failure.ErrorMessage.Should().Be("Cross-field check failed.");
        failure.ErrorCode.Should().BeNull();
        failure.AttemptedValue.Should().BeNull();
    }

    [Fact]
    public void Constructor_NullPropertyName_ThrowsArgumentNullException()
    {
        var act = () => new ValidationFailure(null!, "Message");

        act.Should().Throw<ArgumentNullException>().WithParameterName("propertyName");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_InvalidErrorMessage_ThrowsArgumentException(string? errorMessage)
    {
        var act = () => new ValidationFailure("Amount", errorMessage!);

        act.Should().Throw<ArgumentException>().WithParameterName(nameof(errorMessage));
    }

    [Fact]
    public void DefaultValue_EmptyStruct_ReturnsSafeEmptyStrings()
    {
        ValidationFailure failure = default;

        failure.PropertyName.Should().BeEmpty();
        failure.ErrorMessage.Should().BeEmpty();
        failure.ErrorCode.Should().BeNull();
        failure.AttemptedValue.Should().BeNull();
    }

    [Fact]
    public void Equality_SameValues_ReturnsTrueAndEqualHashCode()
    {
        var left = new ValidationFailure("Code", "Required", "ERR_01", 42);
        var right = new ValidationFailure("Code", "Required", "ERR_01", 42);

        left.Should().Be(right);
        (left == right).Should().BeTrue();
        (left != right).Should().BeFalse();
        left.GetHashCode().Should().Be(right.GetHashCode());
    }

    [Fact]
    public void Equality_DifferentValues_ReturnsFalse()
    {
        var left = new ValidationFailure("Code", "Required", "ERR_01", 42);
        var right = new ValidationFailure("Code", "Required", "ERR_02", 42);

        left.Should().NotBe(right);
        (left != right).Should().BeTrue();
    }
}
