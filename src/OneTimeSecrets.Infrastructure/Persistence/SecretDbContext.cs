using Microsoft.EntityFrameworkCore;
using OneTimeSecrets.Domain.Entities;
using OneTimeSecrets.Infrastructure.Persistence.Configurations;
using OneTimeSecrets.Infrastructure.Persistence.Entities;

namespace OneTimeSecrets.Infrastructure.Persistence;

/// <summary>
/// Контекст EF Core для хранения секретов, ключей идемпотентности и служебных настроек.
/// </summary>
public sealed class SecretDbContext : DbContext
{
    /// <summary>
    /// Создаёт контекст с указанными параметрами.
    /// </summary>
    /// <param name="options">Параметры EF Core.</param>
    public SecretDbContext(DbContextOptions<SecretDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Одноразовые секреты.
    /// </summary>
    public DbSet<Secret> Secrets => Set<Secret>();

    /// <summary>
    /// Использованные ключи идемпотентности генерации.
    /// </summary>
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    /// <summary>
    /// Служебные настройки сервера.
    /// </summary>
    public DbSet<ServerSetting> ServerSettings => Set<ServerSetting>();

    /// <summary>
    /// Представление <c>dbo.People</c> (SQL-задача 3) в виде keyless-сущности.
    /// </summary>
    internal DbSet<PersonName> People => Set<PersonName>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new SecretConfiguration());
        modelBuilder.ApplyConfiguration(new IdempotencyRecordConfiguration());
        modelBuilder.ApplyConfiguration(new ServerSettingConfiguration());
        modelBuilder.ApplyConfiguration(new PersonNameConfiguration());
    }
}
