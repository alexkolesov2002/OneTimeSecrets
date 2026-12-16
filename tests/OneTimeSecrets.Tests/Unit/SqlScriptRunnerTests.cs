using OneTimeSecrets.Tests.Support;

namespace OneTimeSecrets.Tests.Unit;

/// <summary>
/// Тесты разбиения SQL-скриптов на батчи по <c>GO</c> (LF/CRLF, BOM, регистр и пробелы вокруг GO).
/// </summary>
public sealed class SqlScriptRunnerTests
{
    [Fact]
    public void SplitBatches_WithLf_SplitsOnGo()
    {
        var batches = SqlScriptRunner.SplitBatches("SELECT 1;\nGO\nSELECT 2;\n");

        Assert.Equal(["SELECT 1;", "SELECT 2;"], batches);
    }

    [Fact]
    public void SplitBatches_WithCrlf_SplitsOnGo()
    {
        // Свежий клон репозитория на Windows (core.autocrlf=true) отдаёт скрипты с CRLF.
        var batches = SqlScriptRunner.SplitBatches("SELECT 1;\r\nGO\r\nSELECT 2;\r\n");

        Assert.Equal(["SELECT 1;", "SELECT 2;"], batches);
    }

    [Fact]
    public void SplitBatches_HandlesGoVariantsAndBom()
    {
        var script = "\uFEFFSET NOCOUNT ON;\r\n go \r\nSELECT 1;\r\nGo -- конец батча\r\nSELECT 2;";

        var batches = SqlScriptRunner.SplitBatches(script);

        Assert.Equal(["SET NOCOUNT ON;", "SELECT 1;", "SELECT 2;"], batches);
    }
}
