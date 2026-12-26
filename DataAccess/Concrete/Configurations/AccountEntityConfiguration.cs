using Core.Entities.Concrete;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess.Concrete.Configurations;

public class AccountEntityConfiguration : BaseConfiguration<Account>
{
    public override void Configure(EntityTypeBuilder<Account> builder)
    {
        base.Configure(builder);
        // Case-insensitive, so "Admin" and "admin" cannot both exist. Deleted accounts keep their name reserved.
        builder.Property(x => x.Username).HasColumnType("citext");
        builder.HasIndex(x => x.Username).IsUnique();
        builder.ComplexProperty(x => x.DeviceInformation, device => device.ToJson().IsRequired(false));
    }
}
