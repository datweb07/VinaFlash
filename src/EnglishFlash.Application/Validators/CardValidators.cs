using EnglishFlash.Application.DTOs;
using FluentValidation;

namespace EnglishFlash.Application.Validators;

public sealed class CreateCardRequestValidator : AbstractValidator<CreateCardRequest>
{
    public CreateCardRequestValidator()
    {
        RuleFor(x => x.DeckId)
            .NotEmpty().WithMessage("DeckId không hợp lệ.");

        RuleFor(x => x.FrontText)
            .NotEmpty().WithMessage("Từ vựng (mặt trước) không được để trống.")
            .MaximumLength(200).WithMessage("Từ vựng tối đa 200 ký tự.");

        RuleFor(x => x.BackText)
            .NotEmpty().WithMessage("Nghĩa tiếng Việt (mặt sau) không được để trống.")
            .MaximumLength(500).WithMessage("Nghĩa tiếng Việt tối đa 500 ký tự.");

        RuleFor(x => x.Phonetic)
            .MaximumLength(100).WithMessage("Phiên âm tối đa 100 ký tự.");

        RuleFor(x => x.ExampleSentence)
            .MaximumLength(500).WithMessage("Câu ví dụ tối đa 500 ký tự.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000).WithMessage("Ghi chú tối đa 1000 ký tự.");
    }
}

public sealed class UpdateCardRequestValidator : AbstractValidator<UpdateCardRequest>
{
    public UpdateCardRequestValidator()
    {
        RuleFor(x => x.FrontText)
            .NotEmpty().WithMessage("Từ vựng (mặt trước) không được để trống.")
            .MaximumLength(200).WithMessage("Từ vựng tối đa 200 ký tự.");

        RuleFor(x => x.BackText)
            .NotEmpty().WithMessage("Nghĩa tiếng Việt (mặt sau) không được để trống.")
            .MaximumLength(500).WithMessage("Nghĩa tiếng Việt tối đa 500 ký tự.");

        RuleFor(x => x.Phonetic)
            .MaximumLength(100).WithMessage("Phiên âm tối đa 100 ký tự.");

        RuleFor(x => x.ExampleSentence)
            .MaximumLength(500).WithMessage("Câu ví dụ tối đa 500 ký tự.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000).WithMessage("Ghi chú tối đa 1000 ký tự.");
    }
}
