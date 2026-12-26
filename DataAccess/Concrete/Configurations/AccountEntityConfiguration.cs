using Core.Entities.Concrete;
using Core.Enums;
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
        // Unlike the username, a deleted account's address can be used again.
        builder.Property(x => x.Email).HasColumnType("citext");
        builder.HasIndex(x => x.Email).IsUnique().HasFilter($"\"Status\" <> '{nameof(EntityStatus.Deleted)}'");
        builder.PrimitiveCollection(x => x.RecoveryCodes).IsRequired(); // empty, not null, for accounts from before it existed
        builder.ComplexProperty(x => x.DeviceInformation, device => device.ToJson().IsRequired(false));
    }
}
