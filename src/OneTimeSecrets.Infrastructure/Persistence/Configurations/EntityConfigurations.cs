using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OneTimeSecrets.Domain.Entities;
using OneTimeSecrets.Infrastructure.Persistence.Entities;

namespace OneTimeSecrets.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы секретов.
/// </summary>
internal sealed class SecretConfiguration : IEntityTypeConfiguration<Secret>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Secret> builder)
    {
        builder.ToTable("Secrets");
        builder.HasKey(x => x.KeyHash);

        builder.Property(x => x.KeyHash).HasMaxLength(64).IsRequired().IsUnicode(false);
        builder.Property(x => x.Salt).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Nonce).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Ciphertext).IsRequired();
        builder.Property(x => x.Tag).HasMaxLength(16).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.Property(x => x.State).HasConversion<int>().IsRequired();
        builder.Property(x => x.FailedAttempts).IsRequired();
        builder.Property(x => x.ConsumedAt);
        builder.Property(x => x.ConsumedWithIdempotencyKeyHash).HasMaxLength(64).IsUnicode(false);
        builder.Property(x => x.IdempotencyFingerprint).HasMaxLength(64).IsUnicode(false);

        builder.HasIndex(x => x.ExpiresAt).HasDatabaseName("IX_Secrets_ExpiresAt");
        builder.HasIndex(x => x.State).HasDatabaseName("IX_Secrets_State");
    }
}

/// <summary>
/// Конфигурация таблицы ключей идемпотентности.
/// </summary>
internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.HasKey(x => x.KeyHash);

        builder.Property(x => x.KeyHash).HasMaxLength(64).IsRequired().IsUnicode(false);
        builder.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired().IsUnicode(false);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();

        builder.HasIndex(x => x.ExpiresAt).HasDatabaseName("IX_IdempotencyRecords_ExpiresAt");
    }
}

/// <summary>
/// Конфигурация таблицы служебных настроек.
/// </summary>
internal sealed class ServerSettingConfiguration : IEntityTypeConfiguration<ServerSetting>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ServerSetting> builder)
    {
        builder.ToTable("ServerSettings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.IdempotencyPepper).HasMaxLength(64).IsRequired();
    }
}

/// <summary>
/// Конфигурация keyless-сущности поверх представления <c>dbo.People</c>.
/// </summary>
internal sealed class PersonNameConfiguration : IEntityTypeConfiguration<PersonName>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PersonName> builder)
    {
        builder.HasNoKey();
        builder.ToView("People");
        builder.Property(x => x.FullName).HasColumnName("FullName");
    }
}
