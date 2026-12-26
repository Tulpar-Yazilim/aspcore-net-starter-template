using System;
using Core.Entities.Concrete;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess.Concrete.Configurations;

public class LanguageEntityConfiguration : BaseConfiguration<Language>
{
    // Seed rows need constant values: anything generated would show up as a change in every migration.
    private static readonly DateTime SeededAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public override void Configure(EntityTypeBuilder<Language> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Code).IsRequired();
        builder.Property(x => x.Name).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasData(
            new { Id = new Guid("019b76da-a800-7000-8000-000000000001"), Name = "Türkçe", Code = "tr",
                CreatedAt = SeededAt, Status = EntityStatus.Active },
            new { Id = new Guid("019b76da-a800-7000-8000-000000000002"), Name = "English", Code = "en",
                CreatedAt = SeededAt, Status = EntityStatus.Active });
    }
}
