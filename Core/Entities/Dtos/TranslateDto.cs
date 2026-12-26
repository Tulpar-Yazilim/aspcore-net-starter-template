using System;

namespace Core.Entities.Dtos;

public record TranslateDto(Guid Id, string Language, string Code, string Value);
