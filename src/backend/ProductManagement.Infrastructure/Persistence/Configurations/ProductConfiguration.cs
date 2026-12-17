using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductManagement.Domain.Products;

namespace ProductManagement.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Products_Id", "[Id] BETWEEN 100000 AND 999999");
            table.HasCheckConstraint("CK_Products_Stock", "[Stock] >= 0");
            table.HasCheckConstraint("CK_Products_Price", "[Price] >= 0");
        });

        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id)
            .ValueGeneratedOnAdd()
            .HasDefaultValueSql("NEXT VALUE FOR dbo.ProductIdSequence");

        builder.Property(product => product.Name).HasMaxLength(150).IsRequired();
        builder.Property(product => product.Description).HasMaxLength(1000);
        builder.Property(product => product.Price).HasPrecision(18, 2);
        builder.Property<byte[]>("RowVersion").IsRowVersion().IsRequired();

        builder.HasIndex(product => product.Stock);
    }
}
