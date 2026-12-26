using Core.Entities;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess.Concrete.Configurations;

/// <summary>Every BaseEntity needs a configuration that derives from this one and calls base.Configure.</summary>
public abstract class BaseConfiguration<TEntity> : IEntityTypeConfiguration<TEntity> where TEntity : BaseEntity
{
    public virtual void Configure(EntityTypeBuilder<TEntity> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasQueryFilter(x => x.Status != EntityStatus.Deleted);
        // PostgreSQL's xmin: saving a row that someone else changed since it was read is a 409.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
