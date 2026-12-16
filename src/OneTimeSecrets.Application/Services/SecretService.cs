using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Exceptions;
using OneTimeSecrets.Application.Models;
using OneTimeSecrets.Application.Options;
using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Application.Services;

/// <summary>
/// Оркестрирует генерацию и однократное чтение секретов, идемпотентность и защиту от перебора.
/// </summary>
/// <remarks>
/// Сценарий чтения намеренно построен на атомарном условном обновлении состояния в хранилище:
/// из множества одновременных корректных запросов секрет получит ровно один. Идемпотентный повтор
/// того же запроса (с тем же <c>Idempotency-Key</c>) возвращает тот же секрет и не считается вторым чтением.
/// </remarks>
public sealed class SecretService : ISecretService
{
    private readonly ISecretRepository _secrets;
    private readonly IIdempotencyRepository _idempotency;
    private readonly IServerSettingsRepository _settings;
    private readonly ISecretCipher _cipher;
    private readonly ISecretKeyFactory _keys;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly SecretsOptions _options;
    private readonly DatabaseOptions _databaseOptions;
    private readonly InMemoryOperationGate _gate;
    private readonly ILogger<SecretService> _logger;

    /// <summary>
    /// Создаёт сервис секретов.
    /// </summary>
    /// <param name="secrets">Репозиторий секретов.</param>
    /// <param name="idempotency">Репозиторий ключей идемпотентности.</param>
    /// <param name="settings">Репозиторий служебных настроек сервера.</param>
    /// <param name="cipher">Шифратор секретов.</param>
    /// <param name="keys">Фабрика ключей и отпечатков.</param>
    /// <param name="unitOfWork">Транзакционный координатор.</param>
    /// <param name="timeProvider">Источник времени (подменяется в тестах).</param>
    /// <param name="options">Настройки секретов.</param>
    /// <param name="databaseOptions">Настройки хранилища (InMemory или SQL Server).</param>
    /// <param name="gate">Процессная блокировка для InMemory-режима.</param>
    /// <param name="logger">Логгер.</param>
    public SecretService(
        ISecretRepository secrets,
        IIdempotencyRepository idempotency,
        IServerSettingsRepository settings,
        ISecretCipher cipher,
        ISecretKeyFactory keys,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IOptions<SecretsOptions> options,
        IOptions<DatabaseOptions> databaseOptions,
        InMemoryOperationGate gate,
        ILogger<SecretService> logger)
    {
        _secrets = secrets;
        _idempotency = idempotency;
        _settings = settings;
        _cipher = cipher;
        _keys = keys;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _options = options.Value;
        _databaseOptions = databaseOptions.Value;
        _gate = gate;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task<GenerateSecretResult> GenerateAsync(GenerateSecretCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return ExecuteSerializedIfInMemoryAsync(() => GenerateCoreAsync(command, ct), ct);
    }

    private async Task<GenerateSecretResult> GenerateCoreAsync(GenerateSecretCommand command, CancellationToken ct)
    {
        var secret = ValidateSecret(command.Secret);
        var passphrase = ValidatePassphrase(command.Passphrase);
        var idempotencyKey = NormalizeIdempotencyKey(command.IdempotencyKey);

        var now = _timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(_options.TtlMinutes);

        if (idempotencyKey is null)
        {
            return await CreateSecretAsync(secret, passphrase, now, expiresAt, ct).ConfigureAwait(false);
        }

        var pepper = await _settings.GetOrCreatePepperAsync(ct).ConfigureAwait(false);
        var fingerprint = _keys.ComputePayloadFingerprint(secret, passphrase, pepper);
        var idempotencyKeyHash = _keys.ComputeIdempotencyKeyHash(idempotencyKey);
        var secretKey = _keys.DeriveIdempotentKey(idempotencyKey, fingerprint, pepper);
        var keyHash = _keys.ComputeKeyHash(secretKey);

        try
        {
            return await _unitOfWork.ExecuteInTransactionAsync(
                token => UpsertIdempotentSecretAsync(
                    secret, passphrase, keyHash, idempotencyKeyHash, fingerprint, secretKey, now, expiresAt, token),
                ct).ConfigureAwait(false);
        }
        catch (DuplicateKeyException)
        {
            // Параллельный запрос с тем же Idempotency-Key успел первым: читаем его результат.
            var existingIdempotency = await _idempotency.FindAsync(idempotencyKeyHash, ct).ConfigureAwait(false);
            if (existingIdempotency is not null &&
                existingIdempotency.ExpiresAt > now &&
                !string.Equals(existingIdempotency.Fingerprint, fingerprint, StringComparison.Ordinal))
            {
                throw new IdempotencyConflictException();
            }

            var existingSecret = await _secrets.FindByKeyHashAsync(keyHash, ct).ConfigureAwait(false);
            if (existingSecret is not null &&
                existingIdempotency is not null &&
                existingIdempotency.ExpiresAt > now)
            {
                _logger.LogInformation(
                    "Идемпотентный повтор генерации после гонки. KeyPrefix={KeyPrefix}",
                    KeyPrefix(keyHash));
                return new GenerateSecretResult(secretKey, existingSecret.ExpiresAt, IsReplay: true);
            }

            throw;
        }
    }

    /// <inheritdoc />
    public Task<ReadSecretResult> ReadAsync(ReadSecretCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return ExecuteSerializedIfInMemoryAsync(() => ReadCoreAsync(command, ct), ct);
    }

    private async Task<ReadSecretResult> ReadCoreAsync(ReadSecretCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.SecretKey))
        {
            throw new SecretNotFoundException();
        }

        var passphrase = ValidatePassphrase(command.Passphrase);
        var idempotencyKey = NormalizeIdempotencyKey(command.IdempotencyKey);
        var idempotencyKeyHash = idempotencyKey is null ? null : _keys.ComputeIdempotencyKeyHash(idempotencyKey);

        var now = _timeProvider.GetUtcNow();
        var keyHash = _keys.ComputeKeyHash(command.SecretKey.Trim());

        var record = await _secrets.FindByKeyHashAsync(keyHash, ct).ConfigureAwait(false);
        if (record is null)
        {
            throw new SecretNotFoundException();
        }

        if (record.ExpiresAt <= now)
        {
            throw new SecretUnavailableException(
                SecretErrorCodes.SecretExpired,
                "Срок жизни секрета истёк.");
        }

        var encrypted = _cipher.ToEncrypted(record);

        if (record.State == SecretState.Burned)
        {
            throw new SecretUnavailableException(
                SecretErrorCodes.SecretBurned,
                "Секрет заблокирован после превышения числа попыток ввода кодовой фразы.");
        }

        if (record.State == SecretState.Consumed)
        {
            // Идемпотентный повтор того же чтения: тот же Idempotency-Key и верная кодовая фраза.
            if (idempotencyKeyHash is not null &&
                string.Equals(record.ConsumedWithIdempotencyKeyHash, idempotencyKeyHash, StringComparison.Ordinal))
            {
                if (!_cipher.TryDecrypt(passphrase, encrypted, keyHash, out var replaySecret))
                {
                    throw new InvalidPassphraseException();
                }

                _logger.LogInformation(
                    "Идемпотентный повтор чтения секрета. KeyPrefix={KeyPrefix}",
                    KeyPrefix(keyHash));
                return new ReadSecretResult(replaySecret, IsReplay: true);
            }

            throw new SecretUnavailableException(
                SecretErrorCodes.SecretUsed,
                "Секрет уже был прочитан и больше недоступен.");
        }

        // Секрет активен: сначала проверяем кодовую фразу, и только при успехе расходуем секрет.
        if (!_cipher.TryDecrypt(passphrase, encrypted, keyHash, out var secret))
        {
            await _secrets.RegisterFailedAttemptAsync(keyHash, _options.MaxFailedAttempts, ct).ConfigureAwait(false);

            var afterFailure = await _secrets.FindByKeyHashAsync(keyHash, ct).ConfigureAwait(false);
            if (afterFailure?.State == SecretState.Burned)
            {
                _logger.LogWarning(
                    "Секрет заблокирован после исчерпания попыток. KeyPrefix={KeyPrefix}, MaxAttempts={MaxAttempts}",
                    KeyPrefix(keyHash),
                    _options.MaxFailedAttempts);
                throw new SecretUnavailableException(
                    SecretErrorCodes.TooManyAttempts,
                    $"Превышено число попыток ввода кодовой фразы ({_options.MaxFailedAttempts}); секрет заблокирован.");
            }

            throw new InvalidPassphraseException();
        }

        // Атомарно переводим Active -> Consumed. Побеждает ровно один запрос.
        var consumed = await _secrets.TryConsumeAsync(keyHash, now, idempotencyKeyHash, ct).ConfigureAwait(false);
        if (consumed)
        {
            _logger.LogInformation(
                "Секрет прочитан. KeyPrefix={KeyPrefix}, Idempotent={Idempotent}",
                KeyPrefix(keyHash),
                idempotencyKeyHash is not null);
            return new ReadSecretResult(secret);
        }

        // Гонку проиграли: смотрим, что произошло, и отвечаем корректно.
        var current = await _secrets.FindByKeyHashAsync(keyHash, ct).ConfigureAwait(false);
        if (current is null)
        {
            throw new SecretNotFoundException();
        }

        if (current.ExpiresAt <= now)
        {
            throw new SecretUnavailableException(
                SecretErrorCodes.SecretExpired,
                "Срок жизни секрета истёк.");
        }

        if (current.State == SecretState.Consumed &&
            idempotencyKeyHash is not null &&
            string.Equals(current.ConsumedWithIdempotencyKeyHash, idempotencyKeyHash, StringComparison.Ordinal))
        {
            // Параллельный идемпотентный запрос уже прочитал секрет; расшифрованный текст тот же.
            return new ReadSecretResult(secret, IsReplay: true);
        }

        if (current.State == SecretState.Burned)
        {
            throw new SecretUnavailableException(
                SecretErrorCodes.TooManyAttempts,
                "Секрет заблокирован после превышения числа попыток ввода кодовой фразы.");
        }

        throw new SecretUnavailableException(
            SecretErrorCodes.SecretUsed,
            "Секрет уже был прочитан и больше недоступен.");
    }

    private async Task<GenerateSecretResult> CreateSecretAsync(
        string secret,
        string passphrase,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        var secretKey = _keys.CreateRandomKey();
        var keyHash = _keys.ComputeKeyHash(secretKey);
        var encrypted = _cipher.Encrypt(secret, passphrase, keyHash);

        await _secrets.AddAsync(BuildSecret(keyHash, encrypted, now, expiresAt, fingerprint: null), ct)
            .ConfigureAwait(false);

        _logger.LogInformation("Секрет создан. KeyPrefix={KeyPrefix}", KeyPrefix(keyHash));
        return new GenerateSecretResult(secretKey, expiresAt, IsReplay: false);
    }

    private async Task<GenerateSecretResult> UpsertIdempotentSecretAsync(
        string secret,
        string passphrase,
        string keyHash,
        string idempotencyKeyHash,
        string fingerprint,
        string secretKey,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        var idempotencyRecord = await _idempotency.FindTrackedAsync(idempotencyKeyHash, ct).ConfigureAwait(false);

        // Срок действия записи идемпотентности истёк — считаем её отсутствующей: тот же ключ
        // с другим телом после окна идемпотентности является новым запросом.
        var isIdempotencyWindowActive = idempotencyRecord is not null && idempotencyRecord.ExpiresAt > now;
        if (isIdempotencyWindowActive &&
            !string.Equals(idempotencyRecord!.Fingerprint, fingerprint, StringComparison.Ordinal))
        {
            throw new IdempotencyConflictException();
        }

        var existing = await _secrets.FindTrackedByKeyHashAsync(keyHash, ct).ConfigureAwait(false);

        // Секрет ещё жив: это идемпотентный повтор — возвращаем тот же ключ и срок.
        if (existing is not null && existing.ExpiresAt > now)
        {
            await RefreshIdempotencyRecordAsync(idempotencyRecord, idempotencyKeyHash, fingerprint, newExpiresAt: existing.ExpiresAt, now, ct)
                .ConfigureAwait(false);

            _logger.LogInformation("Идемпотентный повтор генерации. KeyPrefix={KeyPrefix}", KeyPrefix(keyHash));
            return new GenerateSecretResult(secretKey, existing.ExpiresAt, IsReplay: true);
        }

        var encrypted = _cipher.Encrypt(secret, passphrase, keyHash);

        if (existing is not null)
        {
            // Истёкший секрет с тем же ключом пересоздаём (окно идемпотентности истекло).
            existing.Salt = encrypted.Salt;
            existing.Nonce = encrypted.Nonce;
            existing.Ciphertext = encrypted.Ciphertext;
            existing.Tag = encrypted.Tag;
            existing.State = SecretState.Active;
            existing.FailedAttempts = 0;
            existing.ConsumedAt = null;
            existing.ConsumedWithIdempotencyKeyHash = null;
            existing.IdempotencyFingerprint = fingerprint;
            existing.CreatedAt = now;
            existing.ExpiresAt = expiresAt;
            await _secrets.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        else
        {
            await _secrets.AddAsync(BuildSecret(keyHash, encrypted, now, expiresAt, fingerprint), ct)
                .ConfigureAwait(false);
        }

        await RefreshIdempotencyRecordAsync(idempotencyRecord, idempotencyKeyHash, fingerprint, newExpiresAt: expiresAt, now, ct)
            .ConfigureAwait(false);

        _logger.LogInformation("Секрет создан идемпотентно. KeyPrefix={KeyPrefix}", KeyPrefix(keyHash));
        return new GenerateSecretResult(secretKey, expiresAt, IsReplay: false);
    }

    private async Task RefreshIdempotencyRecordAsync(
        IdempotencyRecord? existing,
        string idempotencyKeyHash,
        string fingerprint,
        DateTimeOffset newExpiresAt,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (existing is null)
        {
            await _idempotency.AddAsync(
                new IdempotencyRecord
                {
                    KeyHash = idempotencyKeyHash,
                    Fingerprint = fingerprint,
                    CreatedAt = now,
                    ExpiresAt = newExpiresAt,
                },
                ct).ConfigureAwait(false);
            return;
        }

        existing.Fingerprint = fingerprint;
        existing.CreatedAt = now;
        existing.ExpiresAt = newExpiresAt;
        await _idempotency.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static Secret BuildSecret(
        string keyHash,
        EncryptedSecret encrypted,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        string? fingerprint) =>
        new()
        {
            KeyHash = keyHash,
            Salt = encrypted.Salt,
            Nonce = encrypted.Nonce,
            Ciphertext = encrypted.Ciphertext,
            Tag = encrypted.Tag,
            CreatedAt = now,
            ExpiresAt = expiresAt,
            State = SecretState.Active,
            FailedAttempts = 0,
            IdempotencyFingerprint = fingerprint,
        };

    private string ValidateSecret(string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            throw new RequestValidationException("Параметр secret обязателен и не может быть пустым.");
        }

        if (secret.Length > _options.MaxSecretLength)
        {
            throw new RequestValidationException($"Длина секрета не должна превышать {_options.MaxSecretLength} символов.");
        }

        return secret;
    }

    private string ValidatePassphrase(string? passphrase)
    {
        if (string.IsNullOrEmpty(passphrase))
        {
            throw new RequestValidationException("Параметр passphrase обязателен и не может быть пустым.");
        }

        if (passphrase.Length > _options.MaxPassphraseLength)
        {
            throw new RequestValidationException($"Длина кодовой фразы не должна превышать {_options.MaxPassphraseLength} символов.");
        }

        return passphrase;
    }

    private string? NormalizeIdempotencyKey(string? idempotencyKey)
    {
        if (idempotencyKey is null)
        {
            return null;
        }

        var trimmed = idempotencyKey.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        if (trimmed.Length > _options.MaxIdempotencyKeyLength)
        {
            throw new RequestValidationException(
                $"Длина Idempotency-Key не должна превышать {_options.MaxIdempotencyKeyLength} символов.");
        }

        return trimmed;
    }

    private async Task<T> ExecuteSerializedIfInMemoryAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        if (!_databaseOptions.IsInMemory)
        {
            return await operation().ConfigureAwait(false);
        }

        // Для мемори
        await _gate.Semaphore.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await operation().ConfigureAwait(false);
        }
        finally
        {
            _gate.Semaphore.Release();
        }
    }

    private static string KeyPrefix(string keyHash) => keyHash.Length <= 8 ? keyHash : keyHash[..8];
}
