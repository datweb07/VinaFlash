using EnglishFlash.Application.DTOs;
using FluentValidation;

namespace EnglishFlash.Application.Validators;

public sealed class CreateDeckRequestValidator : AbstractValidator<CreateDeckRequest>
{
    public CreateDeckRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên bộ thẻ không được để trống.")
            .MaximumLength(100).WithMessage("Tên bộ thẻ tối đa 100 ký tự.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Mô tả tối đa 500 ký tự.");

        RuleFor(x => x.DailyNewCardLimit)
            .InclusiveBetween(1, 200).WithMessage("Giới hạn thẻ mới mỗi ngày phải từ 1 đến 200.");
    }
}

public sealed class UpdateDeckRequestValidator : AbstractValidator<UpdateDeckRequest>
{
    public UpdateDeckRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên bộ thẻ không được để trống.")
            .MaximumLength(100).WithMessage("Tên bộ thẻ tối đa 100 ký tự.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Mô tả tối đa 500 ký tự.");

        RuleFor(x => x.DailyNewCardLimit)
            .InclusiveBetween(1, 200).WithMessage("Giới hạn thẻ mới mỗi ngày phải từ 1 đến 200.");
    }
}
