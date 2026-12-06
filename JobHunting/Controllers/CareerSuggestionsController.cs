using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobHunting.Controllers;

[ApiController]
[Authorize]
[Route("api/career-suggestions")]
public sealed class CareerSuggestionsController(ICareerSuggestionService service) : ControllerBase
{
    [HttpGet]
    public IActionResult Get([FromQuery] CareerSuggestionQuery query) =>
        service.GetSuggestions(query).ToActionResult(this);
}
