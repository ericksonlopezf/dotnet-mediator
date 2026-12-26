// Copyright © Erickson Lopez. MIT License.
using FluentValidation;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public class IntResultValidator : AbstractValidator<IntResultCommand>
{
    public IntResultValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("Quantity must be positive.");
        RuleFor(x => x.Quantity).LessThanOrEqualTo(1000).WithMessage("Quantity must not exceed 1000.");
    }
}
