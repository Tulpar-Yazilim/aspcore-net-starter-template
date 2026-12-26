using Core.Entities.Concrete;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess.Concrete.Configurations;

public class TranslateEntityConfiguration : BaseConfiguration<Translate>
{
    public override void Configure(EntityTypeBuilder<Translate> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Language).IsRequired();
        builder.Property(x => x.Code).IsRequired();
        builder.Property(x => x.Value).IsRequired();
        builder.HasIndex(x => new { x.Language, x.Code }).IsUnique().HasFilter("\"Status\" <> 'Deleted'");
    }
}
