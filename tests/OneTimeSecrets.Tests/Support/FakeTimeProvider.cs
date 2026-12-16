namespace OneTimeSecrets.Tests.Support;

/// <summary>
/// Управляемый источник времени для тестов срока жизни секретов.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    /// <summary>
    /// Создаёт источник времени с заданным начальным моментом.
    /// </summary>
    /// <param name="start">Начальный момент (UTC).</param>
    public FakeTimeProvider(DateTimeOffset start)
    {
        _now = start;
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>
    /// Сдвигает текущее время вперёд.
    /// </summary>
    /// <param name="delta">Величина сдвига.</param>
    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
}
