using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Business.Handlers.Translates.Commands;
using Business.Handlers.Translates.Queries;
using Core.Entities.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

/// <summary>Texts for message codes (changes need permission translates.manage)</summary>
public class TranslatesController : BaseApiController
{
    /// <summary>List the translations of a language</summary>
    [HttpGet("languages/{language}")]
    public Task<List<TranslateDto>> GetTranslatesByLang(string language, CancellationToken cancellationToken) =>
        Mediator.Send(new GetTranslatesQuery { LanguageCode = language }, cancellationToken);

    /// <summary>Get a translation</summary>
    [HttpGet("{id:guid}")]
    public Task<TranslateDto> GetById(Guid id, CancellationToken cancellationToken) =>
        Mediator.Send(new GetTranslateQuery { Id = id }, cancellationToken);

    /// <summary>Add a translation. Returns its id.</summary>
    [HttpPost("add")]
    public Task<Guid> Add([FromBody] CreateTranslateCommand request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Update a translation</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("update")]
    public async Task<IActionResult> Update([FromBody] UpdateTranslateCommand request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Delete a translation</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await Mediator.Send(new DeleteTranslateCommand { Id = id }, cancellationToken);
        return NoContent();
    }
}
