namespace OneTimeSecrets.Application.Services;

/// <summary>
/// Процессная блокировка для InMemory-режима: сериализует операции с секретами и фоновую очистку.
/// </summary>
/// <remarks>
/// Использовать крайне осторожно, в неправильном месте это даже не выстрел в колено, а в голову. (Я это как раз проговаривал на интервью во вторник)
/// </remarks>
public sealed class InMemoryOperationGate
{
    /// <summary>
    /// Семафор с одной единицей: одновременно выполняется не более одной операции.
    /// </summary>
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}
