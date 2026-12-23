using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Avatar;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class ProfileController : ControllerBase
{
    private readonly IAvatarProfileService _avatarProfileService;
    private readonly IValidator<UpdateProfileCustomizationRequest> _validator;

    public ProfileController(
        IAvatarProfileService avatarProfileService,
        IValidator<UpdateProfileCustomizationRequest> validator)
    {
        _avatarProfileService = avatarProfileService;
        _validator = validator;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(CharacterProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMe(CancellationToken ct)
    {
        var profile = await _avatarProfileService.GetMyProfileAsync(User.GetUserId(), ct);
        return Ok(profile);
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(CharacterProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileCustomizationRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _avatarProfileService.UpdateProfileCustomizationAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "USERNAME_TAKEN"
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }
}

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class AvatarController : ControllerBase
{
    private readonly IAvatarProfileService _avatarProfileService;

    public AvatarController(IAvatarProfileService avatarProfileService)
    {
        _avatarProfileService = avatarProfileService;
    }

    [HttpGet("parts")]
    [ProducesResponseType(typeof(AvatarWardrobeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWardrobe(CancellationToken ct)
    {
        var wardrobe = await _avatarProfileService.GetWardrobeAsync(User.GetUserId(), ct);
        return Ok(wardrobe);
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(AvatarConfigDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAvatar(CancellationToken ct)
    {
        var profile = await _avatarProfileService.GetMyProfileAsync(User.GetUserId(), ct);
        return Ok(profile.Avatar);
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(AvatarConfigDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyAvatar([FromBody] UpdateAvatarRequest request, CancellationToken ct)
    {
        var result = await _avatarProfileService.UpdateAvatarAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }
}
