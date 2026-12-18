using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Application.TestCaseGeneration.Dtos;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/generation-type")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class GenerationTypeController : ControllerBase
{
    [HttpGet]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<IReadOnlyList<GenerationTypeDto>> GetGenerationTypes()
    {
        IReadOnlyList<GenerationTypeDto> types =
        [
            .. GenerationTypeCatalog
                .All.OrderBy(descriptor => descriptor.Name, StringComparer.Ordinal)
                .Select(descriptor => new GenerationTypeDto(
                    descriptor.Name,
                    descriptor.Kind.ToString().ToLowerInvariant(),
                    [.. descriptor.AllowedConstraintKinds.OrderBy(kind => kind, StringComparer.Ordinal)]
                )),
        ];

        return Ok(types);
    }
}